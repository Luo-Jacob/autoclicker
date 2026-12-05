#include "ac_internal.h"
#include <string.h>

/* ---- Thread-safe Event Ring Buffer ---- */
#define AC_EVENT_QUEUE_CAP 256

static CRITICAL_SECTION g_evt_cs;
static AC_Event g_evt_queue[AC_EVENT_QUEUE_CAP];
static int32_t g_evt_head = 0;
static int32_t g_evt_tail = 0;
static int32_t g_evt_inited = 0;

void ac_events_init(void) {
    if (!g_evt_inited) {
        InitializeCriticalSection(&g_evt_cs);
        g_evt_head = 0;
        g_evt_tail = 0;
        g_evt_inited = 1;
    }
}

void ac_events_shutdown(void) {
    if (g_evt_inited) {
        DeleteCriticalSection(&g_evt_cs);
        g_evt_inited = 0;
    }
}

void ac_push_event(int32_t event_type, int32_t target_id, const wchar_t* text) {
    if (!g_evt_inited) return;
    EnterCriticalSection(&g_evt_cs);
    int32_t next = (g_evt_tail + 1) % AC_EVENT_QUEUE_CAP;
    if (next == g_evt_head) {
        /* Drop oldest to avoid blocking */
        g_evt_head = (g_evt_head + 1) % AC_EVENT_QUEUE_CAP;
    }
    AC_Event* e = &g_evt_queue[g_evt_tail];
    e->event_type = event_type;
    e->target_id = target_id;
    if (text) {
        wcsncpy_s(e->text, AC_MAX_KEY_TEXT, text, _TRUNCATE);
    } else {
        e->text[0] = L'\0';
    }
    g_evt_tail = next;
    LeaveCriticalSection(&g_evt_cs);
}

AC_API int32_t AC_CALL ac_poll_event(AC_Event* out_event) {
    if (!g_evt_inited || !out_event) return 0;
    EnterCriticalSection(&g_evt_cs);
    if (g_evt_head == g_evt_tail) {
        LeaveCriticalSection(&g_evt_cs);
        return 0;
    }
    *out_event = g_evt_queue[g_evt_head];
    g_evt_head = (g_evt_head + 1) % AC_EVENT_QUEUE_CAP;
    LeaveCriticalSection(&g_evt_cs);
    return 1;
}

/* ---- Low-Level Keyboard Hook & Hotkey Matcher ---- */
typedef struct {
    int32_t     active;
    int32_t     slot_id;
    int32_t     hold_mode;
    AC_KeyCombo combo;
    int32_t     edge_latched;
} HotkeySlot;

static CRITICAL_SECTION g_hk_cs;
static int32_t g_hk_cs_inited = 0;
static HotkeySlot g_slots[AC_MAX_HOTKEY_SLOTS];

static AC_KeyCombo g_emg_primary;
static int32_t     g_emg_primary_valid = 0;
static int32_t     g_emg_primary_latched = 0;

static int32_t     g_emg_f12_enabled = 1;
static int32_t     g_emg_f12_latched = 0;

static volatile LONG g_recording = 0;
static uint16_t      g_rec_vks[AC_MAX_KEYS_IN_COMBO];
static int32_t       g_rec_count = 0;

/* Macro recorder ring buffer */
#define AC_MACRO_CAP 512
static volatile LONG g_macro_recording = 0;
static ULONGLONG     g_macro_last_tick = 0;
static AC_MacroStep  g_macro_buf[AC_MACRO_CAP];
static int32_t       g_macro_head = 0;
static int32_t       g_macro_tail = 0;
static int32_t       g_macro_ldown_active = 0;
static POINT         g_macro_ldown_pt = {0, 0};
static ULONGLONG     g_macro_ldown_tick = 0;
static int32_t       g_macro_mod_used = 0;

static uint8_t       g_pressed[256];
static HANDLE        g_hk_thread = NULL;
static DWORD         g_hk_tid = 0;
static HANDLE        g_hk_ready_evt = NULL;
static HHOOK         g_hhook = NULL;
static HHOOK         g_mhook = NULL;

static void sync_stale_modifiers(void) {
    static const uint16_t mods[] = { VK_CONTROL, VK_SHIFT, VK_MENU, VK_LWIN };
    for (int i = 0; i < 4; i++) {
        uint16_t m = mods[i];
        if (g_pressed[m] && !(GetAsyncKeyState(m) & 0x8000)) {
            g_pressed[m] = 0;
        }
    }
}

static void push_macro_step_ex(int32_t action_type, int32_t x, int32_t y, int32_t x2, int32_t y2, int32_t hold_ms, ULONGLONG event_tick, const wchar_t* key_text) {
    ULONGLONG now = event_tick ? event_tick : GetTickCount64();
    int32_t delta = (g_macro_last_tick == 0) ? 0 : (int32_t)(now - g_macro_last_tick);
    if (delta < 0) delta = 0;
    g_macro_last_tick = now;

    int32_t next = (g_macro_tail + 1) % AC_MACRO_CAP;
    if (next == g_macro_head) {
        g_macro_head = (g_macro_head + 1) % AC_MACRO_CAP;
    }
    AC_MacroStep* st = &g_macro_buf[g_macro_tail];
    st->action_type = action_type;
    st->coord_x = x;
    st->coord_y = y;
    st->coord_x2 = x2;
    st->coord_y2 = y2;
    st->hold_ms = hold_ms;
    st->delay_before_ms = delta;
    if (key_text) {
        wcsncpy_s(st->key_combo, AC_MAX_KEY_TEXT, key_text, _TRUNCATE);
    } else {
        st->key_combo[0] = L'\0';
    }
    g_macro_tail = next;
}

static int is_mod_vk_local(uint16_t vk) {
    uint16_t n = ac_normalize_vk(vk);
    return (n == VK_CONTROL || n == VK_SHIFT || n == VK_MENU || n == VK_LWIN);
}

static int is_combo_pressed(const AC_KeyCombo* combo) {
    if (!combo || combo->count <= 0) return 0;
    for (int32_t i = 0; i < combo->count; i++) {
        uint16_t vk = combo->vks[i];
        if (vk >= 256 || !g_pressed[vk]) return 0;
    }
    return 1;
}

static int count_pressed_keys(void) {
    int c = 0;
    for (int i = 0; i < 256; i++) {
        if (g_pressed[i]) c++;
    }
    return c;
}

static int process_vk_event(uint16_t vk, int is_down, int is_up) {
    if (vk >= 256 || (!is_down && !is_up)) return 0;

    EnterCriticalSection(&g_hk_cs);
    if (is_down) {
        sync_stale_modifiers();
    }
    int was_down = g_pressed[vk];
    g_pressed[vk] = is_down ? 1 : 0;

    /* Recording mode: swallow input so UI buttons / shortcuts don't fire */
    if (InterlockedCompareExchange(&g_recording, 1, 1) == 1) {
        if (is_down) {
            int exists = 0;
            for (int32_t i = 0; i < g_rec_count; i++) {
                if (g_rec_vks[i] == vk) { exists = 1; break; }
            }
            if (!exists && g_rec_count < AC_MAX_KEYS_IN_COMBO) {
                g_rec_vks[g_rec_count++] = vk;
            }
            if (g_rec_count >= AC_MAX_KEYS_IN_COMBO) {
                wchar_t buf[AC_MAX_KEY_TEXT];
                ac_format_combo(g_rec_vks, g_rec_count, buf, AC_MAX_KEY_TEXT);
                InterlockedExchange(&g_recording, 0);
                g_rec_count = 0;
                ac_push_event(AC_EVT_HOTKEY_RECORDED, 0, buf);
            }
        } else if (is_up && g_rec_count > 0 && count_pressed_keys() == 0) {
            wchar_t buf[AC_MAX_KEY_TEXT];
            ac_format_combo(g_rec_vks, g_rec_count, buf, AC_MAX_KEY_TEXT);
            InterlockedExchange(&g_recording, 0);
            g_rec_count = 0;
            ac_push_event(AC_EVT_HOTKEY_RECORDED, 0, buf);
        }
        LeaveCriticalSection(&g_hk_cs);
        return 1;
    }

    /* Macro recording: merge modifiers + key into single combo step */
    if (InterlockedCompareExchange(&g_macro_recording, 1, 1) == 1) {
        if (is_down && !was_down) {
            if (is_mod_vk_local(vk)) {
                g_macro_mod_used = 0;
            } else {
                uint16_t vks[AC_MAX_KEYS_IN_COMBO];
                int32_t cnt = 0;
                static const uint16_t mods[] = { VK_CONTROL, VK_MENU, VK_SHIFT, VK_LWIN };
                for (int i = 0; i < 4; i++) {
                    if (g_pressed[mods[i]] && cnt < AC_MAX_KEYS_IN_COMBO - 1) {
                        vks[cnt++] = mods[i];
                        g_macro_mod_used = 1;
                    }
                }
                vks[cnt++] = vk;
                wchar_t kbuf[AC_MAX_KEY_TEXT];
                ac_format_combo(vks, cnt, kbuf, AC_MAX_KEY_TEXT);
                push_macro_step_ex(AC_ACT_KEY, 0, 0, 0, 0, 15, 0, kbuf);
            }
        } else if (is_up && is_mod_vk_local(vk) && !g_macro_mod_used) {
            wchar_t kbuf[AC_MAX_KEY_TEXT];
            ac_format_combo(&vk, 1, kbuf, AC_MAX_KEY_TEXT);
            push_macro_step_ex(AC_ACT_KEY, 0, 0, 0, 0, 15, 0, kbuf);
            g_macro_mod_used = 1;
        }
    }

    /* Emergency stop check: primary */
    if (g_emg_primary_valid) {
        if (is_combo_pressed(&g_emg_primary)) {
            if (!g_emg_primary_latched) {
                g_emg_primary_latched = 1;
                InterlockedExchange(&g_emergency_flag, 1);
                if (g_global_stop_event) SetEvent(g_global_stop_event);
                ac_push_event(AC_EVT_EMERGENCY_STOP, 0, NULL);
            }
        } else {
            g_emg_primary_latched = 0;
        }
    }

    /* Emergency stop check: Ctrl+Alt+F12 */
    if (g_emg_f12_enabled) {
        if (g_pressed[VK_CONTROL] && g_pressed[VK_MENU] && g_pressed[VK_F12]) {
            if (!g_emg_f12_latched) {
                g_emg_f12_latched = 1;
                InterlockedExchange(&g_emergency_flag, 1);
                if (g_global_stop_event) SetEvent(g_global_stop_event);
                ac_push_event(AC_EVT_EMERGENCY_STOP, 1, NULL);
            }
        } else {
            g_emg_f12_latched = 0;
        }
    }

    /* Registered binding/flow hotkeys */
    for (int32_t i = 0; i < AC_MAX_HOTKEY_SLOTS; i++) {
        if (!g_slots[i].active) continue;
        if (is_combo_pressed(&g_slots[i].combo)) {
            if (!g_slots[i].edge_latched) {
                g_slots[i].edge_latched = 1;
                ac_push_event(AC_EVT_HOTKEY_TRIGGER, g_slots[i].slot_id, NULL);
            }
        } else {
            if (g_slots[i].edge_latched) {
                g_slots[i].edge_latched = 0;
                if (g_slots[i].hold_mode) {
                    ac_push_event(AC_EVT_HOTKEY_RELEASE, g_slots[i].slot_id, NULL);
                }
            }
        }
    }

    LeaveCriticalSection(&g_hk_cs);
    return 0;
}

static LRESULT CALLBACK ll_keyboard_proc(int nCode, WPARAM wParam, LPARAM lParam) {
    if (nCode == HC_ACTION && lParam != 0) {
        const KBDLLHOOKSTRUCT* kb = (const KBDLLHOOKSTRUCT*)lParam;
        if (!(kb->flags & LLKHF_INJECTED)) {
            uint16_t vk = ac_normalize_vk((uint16_t)(kb->vkCode & 0xFF));
            int is_down = (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN);
            int is_up   = (wParam == WM_KEYUP   || wParam == WM_SYSKEYUP);
            if (process_vk_event(vk, is_down, is_up)) {
                return 1;
            }
        }
    }
    return CallNextHookEx(g_hhook, nCode, wParam, lParam);
}

static LRESULT CALLBACK ll_mouse_proc(int nCode, WPARAM wParam, LPARAM lParam) {
    if (nCode == HC_ACTION && lParam != 0) {
        const MSLLHOOKSTRUCT* ms = (const MSLLHOOKSTRUCT*)lParam;
        if (!(ms->flags & LLMHF_INJECTED)) {
            if (wParam == WM_XBUTTONDOWN || wParam == WM_XBUTTONUP) {
                WORD xbtn = HIWORD(ms->mouseData);
                uint16_t vk = (xbtn == XBUTTON1) ? VK_XBUTTON1 : (xbtn == XBUTTON2 ? VK_XBUTTON2 : 0);
                if (vk != 0 && process_vk_event(vk, wParam == WM_XBUTTONDOWN, wParam == WM_XBUTTONUP)) {
                    return 1;
                }
            }
            if (InterlockedCompareExchange(&g_macro_recording, 1, 1) == 1) {
                if (wParam == WM_LBUTTONDOWN) {
                    EnterCriticalSection(&g_hk_cs);
                    g_macro_ldown_active = 1;
                    g_macro_ldown_pt = ms->pt;
                    g_macro_ldown_tick = GetTickCount64();
                    LeaveCriticalSection(&g_hk_cs);
                } else if (wParam == WM_LBUTTONUP) {
                    EnterCriticalSection(&g_hk_cs);
                    if (g_macro_ldown_active) {
                        g_macro_ldown_active = 0;
                        int32_t dx = ms->pt.x - g_macro_ldown_pt.x;
                        int32_t dy = ms->pt.y - g_macro_ldown_pt.y;
                        if (dx < 0) dx = -dx;
                        if (dy < 0) dy = -dy;
                        int32_t dur = (int32_t)(GetTickCount64() - g_macro_ldown_tick);
                        if (dx > 12 || dy > 12) {
                            push_macro_step_ex(AC_ACT_MOUSE_DRAG, g_macro_ldown_pt.x, g_macro_ldown_pt.y, ms->pt.x, ms->pt.y, dur > 20 ? dur : 150, g_macro_ldown_tick, NULL);
                            g_macro_last_tick = GetTickCount64();
                        } else {
                            push_macro_step_ex(AC_ACT_MOUSE_LEFT, g_macro_ldown_pt.x, g_macro_ldown_pt.y, 0, 0, dur > 10 ? dur : 15, g_macro_ldown_tick, NULL);
                        }
                    }
                    LeaveCriticalSection(&g_hk_cs);
                } else {
                    int32_t act = -1;
                    if (wParam == WM_RBUTTONDOWN) act = AC_ACT_MOUSE_RIGHT;
                    else if (wParam == WM_MBUTTONDOWN) act = AC_ACT_MOUSE_MIDDLE;
                    else if (wParam == WM_XBUTTONDOWN) {
                        act = (HIWORD(ms->mouseData) == XBUTTON2) ? AC_ACT_MOUSE_X2 : AC_ACT_MOUSE_X1;
                    } else if (wParam == WM_MOUSEWHEEL) {
                        short d = (short)HIWORD(ms->mouseData);
                        act = (d >= 0) ? AC_ACT_WHEEL_UP : AC_ACT_WHEEL_DOWN;
                    }
                    if (act >= 0) {
                        EnterCriticalSection(&g_hk_cs);
                        push_macro_step_ex(act, ms->pt.x, ms->pt.y, 0, 0, 15, 0, NULL);
                        LeaveCriticalSection(&g_hk_cs);
                    }
                }
            }
        }
    }
    return CallNextHookEx(g_mhook, nCode, wParam, lParam);
}

static DWORD WINAPI hotkey_thread_proc(LPVOID param) {
    (void)param;
    g_hk_tid = GetCurrentThreadId();
    g_hhook = SetWindowsHookExW(WH_KEYBOARD_LL, ll_keyboard_proc, GetModuleHandleW(NULL), 0);
    g_mhook = SetWindowsHookExW(WH_MOUSE_LL, ll_mouse_proc, GetModuleHandleW(NULL), 0);
    if (g_hk_ready_evt) SetEvent(g_hk_ready_evt);

    MSG msg;
    while (GetMessageW(&msg, NULL, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }

    if (g_hhook) { UnhookWindowsHookEx(g_hhook); g_hhook = NULL; }
    if (g_mhook) { UnhookWindowsHookEx(g_mhook); g_mhook = NULL; }
    return 0;
}

int32_t ac_hotkey_start(void) {
    if (!g_hk_cs_inited) {
        InitializeCriticalSection(&g_hk_cs);
        g_hk_cs_inited = 1;
    }
    memset(g_slots, 0, sizeof(g_slots));
    memset(g_pressed, 0, sizeof(g_pressed));
    ac_parse_combo(L"Ctrl+Alt+K", &g_emg_primary);
    g_emg_primary_valid = 1;
    g_emg_f12_enabled = 1;

    g_hk_ready_evt = CreateEventW(NULL, TRUE, FALSE, NULL);
    g_hk_thread = CreateThread(NULL, 0, hotkey_thread_proc, NULL, 0, &g_hk_tid);
    if (!g_hk_thread) {
        if (g_hk_ready_evt) { CloseHandle(g_hk_ready_evt); g_hk_ready_evt = NULL; }
        return 0;
    }
    if (g_hk_ready_evt) {
        WaitForSingleObject(g_hk_ready_evt, 2000);
        CloseHandle(g_hk_ready_evt);
        g_hk_ready_evt = NULL;
    }
    return 1;
}

void ac_hotkey_stop(void) {
    if (g_hk_thread) {
        if (g_hk_tid) PostThreadMessageW(g_hk_tid, WM_QUIT, 0, 0);
        WaitForSingleObject(g_hk_thread, 2000);
        CloseHandle(g_hk_thread);
        g_hk_thread = NULL;
        g_hk_tid = 0;
    }
    if (g_hk_cs_inited) {
        DeleteCriticalSection(&g_hk_cs);
        g_hk_cs_inited = 0;
    }
}

AC_API int32_t AC_CALL ac_set_emergency_hotkeys(const wchar_t* primary_combo, int32_t enable_f12_backup) {
    if (!g_hk_cs_inited) return 0;
    EnterCriticalSection(&g_hk_cs);
    if (primary_combo && primary_combo[0] != L'\0') {
        g_emg_primary_valid = ac_parse_combo(primary_combo, &g_emg_primary);
    } else {
        g_emg_primary_valid = 0;
    }
    g_emg_primary_latched = 0;
    g_emg_f12_enabled = enable_f12_backup ? 1 : 0;
    g_emg_f12_latched = 0;
    LeaveCriticalSection(&g_hk_cs);
    return g_emg_primary_valid;
}

AC_API int32_t AC_CALL ac_register_hotkey(int32_t slot_id, const wchar_t* combo_text, int32_t hold_mode) {
    if (!g_hk_cs_inited) return 0;
    AC_KeyCombo combo;
    if (!ac_parse_combo(combo_text, &combo)) return 0;

    EnterCriticalSection(&g_hk_cs);
    int32_t free_idx = -1;
    for (int32_t i = 0; i < AC_MAX_HOTKEY_SLOTS; i++) {
        if (g_slots[i].active && g_slots[i].slot_id == slot_id) {
            g_slots[i].combo = combo;
            g_slots[i].hold_mode = hold_mode ? 1 : 0;
            g_slots[i].edge_latched = 0;
            LeaveCriticalSection(&g_hk_cs);
            return 1;
        }
        if (!g_slots[i].active && free_idx < 0) free_idx = i;
    }
    if (free_idx >= 0) {
        g_slots[free_idx].active = 1;
        g_slots[free_idx].slot_id = slot_id;
        g_slots[free_idx].hold_mode = hold_mode ? 1 : 0;
        g_slots[free_idx].combo = combo;
        g_slots[free_idx].edge_latched = 0;
    }
    LeaveCriticalSection(&g_hk_cs);
    return free_idx >= 0 ? 1 : 0;
}

AC_API void AC_CALL ac_unregister_hotkey(int32_t slot_id) {
    if (!g_hk_cs_inited) return;
    EnterCriticalSection(&g_hk_cs);
    for (int32_t i = 0; i < AC_MAX_HOTKEY_SLOTS; i++) {
        if (g_slots[i].active && g_slots[i].slot_id == slot_id) {
            g_slots[i].active = 0;
        }
    }
    LeaveCriticalSection(&g_hk_cs);
}

AC_API void AC_CALL ac_clear_hotkeys(void) {
    if (!g_hk_cs_inited) return;
    EnterCriticalSection(&g_hk_cs);
    for (int32_t i = 0; i < AC_MAX_HOTKEY_SLOTS; i++) {
        g_slots[i].active = 0;
    }
    LeaveCriticalSection(&g_hk_cs);
}

AC_API void AC_CALL ac_begin_hotkey_record(void) {
    if (!g_hk_cs_inited) return;
    EnterCriticalSection(&g_hk_cs);
    g_rec_count = 0;
    memset(g_pressed, 0, sizeof(g_pressed));
    InterlockedExchange(&g_recording, 1);
    LeaveCriticalSection(&g_hk_cs);
}

AC_API void AC_CALL ac_cancel_hotkey_record(void) {
    InterlockedExchange(&g_recording, 0);
    g_rec_count = 0;
}

int32_t ac_is_recording_hotkey_internal(void) {
    return InterlockedCompareExchange(&g_recording, 1, 1) == 1 ? 1 : 0;
}

int32_t ac_is_recording_macro_internal(void) {
    return InterlockedCompareExchange(&g_macro_recording, 1, 1) == 1 ? 1 : 0;
}

AC_API void AC_CALL ac_begin_macro_record(void) {
    if (!g_hk_cs_inited) return;
    EnterCriticalSection(&g_hk_cs);
    g_macro_head = 0;
    g_macro_tail = 0;
    g_macro_ldown_active = 0;
    g_macro_mod_used = 1;
    g_macro_last_tick = GetTickCount64();
    InterlockedExchange(&g_macro_recording, 1);
    LeaveCriticalSection(&g_hk_cs);
}

AC_API void AC_CALL ac_stop_macro_record(void) {
    InterlockedExchange(&g_macro_recording, 0);
}

AC_API int32_t AC_CALL ac_poll_macro_step(AC_MacroStep* out_step) {
    if (!g_hk_cs_inited || !out_step) return 0;
    EnterCriticalSection(&g_hk_cs);
    if (g_macro_head == g_macro_tail) {
        LeaveCriticalSection(&g_hk_cs);
        return 0;
    }
    *out_step = g_macro_buf[g_macro_head];
    g_macro_head = (g_macro_head + 1) % AC_MACRO_CAP;
    LeaveCriticalSection(&g_hk_cs);
    return 1;
}
