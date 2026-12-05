#include "ac_internal.h"
#include <string.h>
#include <wctype.h>
#include <stdio.h>
#include <stdlib.h>

typedef struct {
    const wchar_t* name;
    uint16_t vk;
} KeyNameMap;

static const KeyNameMap g_key_map[] = {
    { L"Ctrl",      VK_CONTROL },
    { L"Control",   VK_CONTROL },
    { L"Alt",       VK_MENU },
    { L"Shift",     VK_SHIFT },
    { L"Win",       VK_LWIN },
    { L"Apps",      VK_APPS },
    { L"Menu",      VK_APPS },
    { L"Enter",     VK_RETURN },
    { L"Return",    VK_RETURN },
    { L"Space",     VK_SPACE },
    { L"Tab",       VK_TAB },
    { L"Esc",       VK_ESCAPE },
    { L"Escape",    VK_ESCAPE },
    { L"Backspace", VK_BACK },
    { L"Back",      VK_BACK },
    { L"Delete",    VK_DELETE },
    { L"Del",       VK_DELETE },
    { L"Insert",    VK_INSERT },
    { L"Ins",       VK_INSERT },
    { L"Home",      VK_HOME },
    { L"End",       VK_END },
    { L"PageUp",    VK_PRIOR },
    { L"PgUp",      VK_PRIOR },
    { L"PageDown",  VK_NEXT },
    { L"PgDn",      VK_NEXT },
    { L"Up",        VK_UP },
    { L"Down",      VK_DOWN },
    { L"Left",      VK_LEFT },
    { L"Right",     VK_RIGHT },
    { L"CapsLock",  VK_CAPITAL },
    { L"NumLock",   VK_NUMLOCK },
    { L"ScrollLock",VK_SCROLL },
    { L"PrintScreen",VK_SNAPSHOT },
    { L"Pause",     VK_PAUSE },
    { L"MouseX1",   VK_XBUTTON1 },
    { L"MouseX2",   VK_XBUTTON2 },
    { L"F1",  VK_F1  }, { L"F2",  VK_F2  }, { L"F3",  VK_F3  }, { L"F4",  VK_F4  },
    { L"F5",  VK_F5  }, { L"F6",  VK_F6  }, { L"F7",  VK_F7  }, { L"F8",  VK_F8  },
    { L"F9",  VK_F9  }, { L"F10", VK_F10 }, { L"F11", VK_F11 }, { L"F12", VK_F12 },
    { L"F13", VK_F13 }, { L"F14", VK_F14 }, { L"F15", VK_F15 }, { L"F16", VK_F16 },
    { L"F17", VK_F17 }, { L"F18", VK_F18 }, { L"F19", VK_F19 }, { L"F20", VK_F20 },
    { L"F21", VK_F21 }, { L"F22", VK_F22 }, { L"F23", VK_F23 }, { L"F24", VK_F24 },
    { L"Numpad0", VK_NUMPAD0 }, { L"Numpad1", VK_NUMPAD1 }, { L"Numpad2", VK_NUMPAD2 },
    { L"Numpad3", VK_NUMPAD3 }, { L"Numpad4", VK_NUMPAD4 }, { L"Numpad5", VK_NUMPAD5 },
    { L"Numpad6", VK_NUMPAD6 }, { L"Numpad7", VK_NUMPAD7 }, { L"Numpad8", VK_NUMPAD8 },
    { L"Numpad9", VK_NUMPAD9 },
    { L"NumpadPlus", VK_ADD }, { L"Numpad+", VK_ADD }, { L"Numpad-", VK_SUBTRACT },
    { L"Numpad*", VK_MULTIPLY }, { L"Numpad/", VK_DIVIDE }, { L"Numpad.", VK_DECIMAL },
    { L"Plus", VK_OEM_PLUS },
    { L"-", VK_OEM_MINUS }, { L"=", VK_OEM_PLUS },
    { L"[", VK_OEM_4 }, { L"]", VK_OEM_6 }, { L"\\", VK_OEM_5 },
    { L";", VK_OEM_1 }, { L"'", VK_OEM_7 },
    { L",", VK_OEM_COMMA }, { L".", VK_OEM_PERIOD }, { L"/", VK_OEM_2 },
    { L"`", VK_OEM_3 }
};

uint16_t ac_normalize_vk(uint16_t vk) {
    switch (vk) {
        case VK_LCONTROL:
        case VK_RCONTROL: return VK_CONTROL;
        case VK_LSHIFT:
        case VK_RSHIFT:   return VK_SHIFT;
        case VK_LMENU:
        case VK_RMENU:    return VK_MENU;
        case VK_RWIN:     return VK_LWIN;
        default:          return vk;
    }
}

static int is_modifier_vk(uint16_t vk) {
    vk = ac_normalize_vk(vk);
    return (vk == VK_CONTROL || vk == VK_SHIFT || vk == VK_MENU || vk == VK_LWIN);
}

static int is_extended_vk(uint16_t vk) {
    switch (vk) {
        case VK_INSERT:
        case VK_DELETE:
        case VK_HOME:
        case VK_END:
        case VK_PRIOR:
        case VK_NEXT:
        case VK_LEFT:
        case VK_RIGHT:
        case VK_UP:
        case VK_DOWN:
        case VK_RCONTROL:
        case VK_RMENU:
        case VK_LWIN:
        case VK_RWIN:
        case VK_APPS:
        case VK_DIVIDE:
        case VK_NUMLOCK:
        case VK_SNAPSHOT:
            return 1;
        default:
            return 0;
    }
}

static uint16_t parse_single_key(const wchar_t* token) {
    size_t len = wcslen(token);
    if (len == 0) return 0;

    if (len == 1) {
        wchar_t ch = towupper(token[0]);
        if ((ch >= L'A' && ch <= L'Z') || (ch >= L'0' && ch <= L'9')) {
            return (uint16_t)ch;
        }
    }

    size_t n = sizeof(g_key_map) / sizeof(g_key_map[0]);
    for (size_t i = 0; i < n; i++) {
        if (_wcsicmp(token, g_key_map[i].name) == 0) {
            return g_key_map[i].vk;
        }
    }

    if (len == 1) {
        SHORT res = VkKeyScanW(token[0]);
        if (res != -1) {
            return (uint16_t)(res & 0xFF);
        }
    }
    return 0;
}

int32_t ac_parse_combo(const wchar_t* text, AC_KeyCombo* out_combo) {
    if (!out_combo) return 0;
    memset(out_combo, 0, sizeof(*out_combo));
    if (!text || text[0] == L'\0') return 0;

    wchar_t buf[AC_MAX_KEY_TEXT];
    wcsncpy_s(buf, AC_MAX_KEY_TEXT, text, _TRUNCATE);

    /* Trim outer whitespace */
    const wchar_t* p = buf;
    while (*p == L' ' || *p == L'\t') p++;
    if (*p == L'\0') return 0;

    /* Special case: single literal "+" */
    if (wcscmp(p, L"+") == 0) {
        out_combo->vks[0] = VK_OEM_PLUS;
        out_combo->count = 1;
        return 1;
    }

    while (*p && out_combo->count < AC_MAX_KEYS_IN_COMBO) {
        while (*p == L' ' || *p == L'\t' || *p == L'+') p++;
        if (*p == L'\0') break;

        uint16_t vk = 0;
        /* Handle "Numpad+" explicitly before splitting on '+' */
        if (_wcsnicmp(p, L"Numpad+", 7) == 0 && (p[7] == L'\0' || p[7] == L'+' || p[7] == L' ')) {
            vk = VK_ADD;
            p += 7;
        } else {
            const wchar_t* start = p;
            while (*p && *p != L'+') p++;

            wchar_t token[64];
            size_t tlen = (size_t)(p - start);
            while (tlen > 0 && (start[tlen - 1] == L' ' || start[tlen - 1] == L'\t')) tlen--;
            if (tlen >= 64) tlen = 63;
            wcsncpy_s(token, 64, start, tlen);
            token[tlen] = L'\0';

            vk = parse_single_key(token);
        }

        if (vk == 0) return 0;

        vk = ac_normalize_vk(vk);
        int dup = 0;
        for (int32_t i = 0; i < out_combo->count; i++) {
            if (out_combo->vks[i] == vk) { dup = 1; break; }
        }
        if (!dup) {
            out_combo->vks[out_combo->count++] = vk;
        }
    }
    return out_combo->count > 0 ? 1 : 0;
}

AC_API int32_t AC_CALL ac_validate_combo(const wchar_t* combo_text) {
    AC_KeyCombo combo;
    return ac_parse_combo(combo_text, &combo);
}

static void vk_to_name(uint16_t vk, wchar_t* out_buf, int32_t buf_len) {
    vk = ac_normalize_vk(vk);
    if ((vk >= L'A' && vk <= L'Z') || (vk >= L'0' && vk <= L'9')) {
        swprintf_s(out_buf, (size_t)buf_len, L"%c", (wchar_t)vk);
        return;
    }
    size_t n = sizeof(g_key_map) / sizeof(g_key_map[0]);
    for (size_t i = 0; i < n; i++) {
        if (g_key_map[i].vk == vk) {
            wcsncpy_s(out_buf, (size_t)buf_len, g_key_map[i].name, _TRUNCATE);
            return;
        }
    }
    swprintf_s(out_buf, (size_t)buf_len, L"VK_%02X", vk);
}

static int mod_rank(uint16_t vk) {
    switch (vk) {
        case VK_CONTROL: return 0;
        case VK_MENU:    return 1;
        case VK_SHIFT:   return 2;
        case VK_LWIN:    return 3;
        default:         return 4;
    }
}

void ac_format_combo(const uint16_t* vks, int32_t count, wchar_t* out_buf, int32_t buf_len) {
    if (!out_buf || buf_len <= 0) return;
    out_buf[0] = L'\0';
    if (!vks || count <= 0) return;

    uint16_t sorted[AC_MAX_KEYS_IN_COMBO];
    int32_t n = count > AC_MAX_KEYS_IN_COMBO ? AC_MAX_KEYS_IN_COMBO : count;
    for (int32_t i = 0; i < n; i++) sorted[i] = ac_normalize_vk(vks[i]);

    for (int32_t i = 0; i < n - 1; i++) {
        for (int32_t j = i + 1; j < n; j++) {
            int ri = mod_rank(sorted[i]), rj = mod_rank(sorted[j]);
            if (rj < ri || (ri == rj && sorted[j] < sorted[i])) {
                uint16_t tmp = sorted[i];
                sorted[i] = sorted[j];
                sorted[j] = tmp;
            }
        }
    }

    for (int32_t i = 0; i < n; i++) {
        wchar_t name[32];
        vk_to_name(sorted[i], name, 32);
        if (i > 0) wcscat_s(out_buf, (size_t)buf_len, L"+");
        wcscat_s(out_buf, (size_t)buf_len, name);
    }
}

void ac_mouse_move_to(int32_t x, int32_t y) {
    SetCursorPos(x, y);
    int vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
    int vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
    int vw = GetSystemMetrics(SM_CXVIRTUALSCREEN);
    int vh = GetSystemMetrics(SM_CYVIRTUALSCREEN);
    if (vw > 1 && vh > 1) {
        INPUT inp;
        ZeroMemory(&inp, sizeof(inp));
        inp.type = INPUT_MOUSE;
        inp.mi.dwFlags = MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE | MOUSEEVENTF_VIRTUALDESK;
        inp.mi.dx = (LONG)(((double)(x - vx) * 65535.0) / (double)(vw - 1));
        inp.mi.dy = (LONG)(((double)(y - vy) * 65535.0) / (double)(vh - 1));
        SendInput(1, &inp, sizeof(INPUT));
    }
}

void ac_wheel_delta(int32_t delta) {
    INPUT inp;
    ZeroMemory(&inp, sizeof(inp));
    inp.type = INPUT_MOUSE;
    inp.mi.dwFlags = MOUSEEVENTF_WHEEL;
    inp.mi.mouseData = (DWORD)delta;
    SendInput(1, &inp, sizeof(INPUT));
}

void ac_mouse_down(int32_t button, int32_t use_fixed, int32_t x, int32_t y, int32_t restore_cursor, POINT* out_orig_pt, int32_t* out_moved) {
    if (out_moved) *out_moved = 0;
    if (use_fixed) {
        if (restore_cursor && out_orig_pt) {
            GetCursorPos(out_orig_pt);
            if (out_moved) *out_moved = 1;
        }
        ac_mouse_move_to(x, y);
    }

    INPUT inp;
    ZeroMemory(&inp, sizeof(inp));
    inp.type = INPUT_MOUSE;
    switch (button) {
        case AC_ACT_MOUSE_RIGHT:  inp.mi.dwFlags = MOUSEEVENTF_RIGHTDOWN; break;
        case AC_ACT_MOUSE_MIDDLE: inp.mi.dwFlags = MOUSEEVENTF_MIDDLEDOWN; break;
        case AC_ACT_MOUSE_X1:     inp.mi.dwFlags = MOUSEEVENTF_XDOWN; inp.mi.mouseData = XBUTTON1; break;
        case AC_ACT_MOUSE_X2:     inp.mi.dwFlags = MOUSEEVENTF_XDOWN; inp.mi.mouseData = XBUTTON2; break;
        case AC_ACT_WHEEL_UP:     inp.mi.dwFlags = MOUSEEVENTF_WHEEL; inp.mi.mouseData = WHEEL_DELTA; break;
        case AC_ACT_WHEEL_DOWN:   inp.mi.dwFlags = MOUSEEVENTF_WHEEL; inp.mi.mouseData = (DWORD)(-WHEEL_DELTA); break;
        default:                  inp.mi.dwFlags = MOUSEEVENTF_LEFTDOWN; break;
    }
    SendInput(1, &inp, sizeof(INPUT));
}

void ac_mouse_up(int32_t button, int32_t restore_cursor, POINT orig_pt, int32_t moved) {
    if (button != AC_ACT_WHEEL_UP && button != AC_ACT_WHEEL_DOWN) {
        INPUT inp;
        ZeroMemory(&inp, sizeof(inp));
        inp.type = INPUT_MOUSE;
        switch (button) {
            case AC_ACT_MOUSE_RIGHT:  inp.mi.dwFlags = MOUSEEVENTF_RIGHTUP; break;
            case AC_ACT_MOUSE_MIDDLE: inp.mi.dwFlags = MOUSEEVENTF_MIDDLEUP; break;
            case AC_ACT_MOUSE_X1:     inp.mi.dwFlags = MOUSEEVENTF_XUP; inp.mi.mouseData = XBUTTON1; break;
            case AC_ACT_MOUSE_X2:     inp.mi.dwFlags = MOUSEEVENTF_XUP; inp.mi.mouseData = XBUTTON2; break;
            default:                  inp.mi.dwFlags = MOUSEEVENTF_LEFTUP; break;
        }
        SendInput(1, &inp, sizeof(INPUT));
    }

    if (restore_cursor && moved) {
        SetCursorPos(orig_pt.x, orig_pt.y);
    }
}

static void send_single_key(uint16_t vk, int is_up) {
    INPUT inp;
    ZeroMemory(&inp, sizeof(inp));
    inp.type = INPUT_KEYBOARD;
    inp.ki.wVk = vk;
    inp.ki.wScan = (WORD)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC);
    inp.ki.dwFlags = (is_up ? KEYEVENTF_KEYUP : 0) | (is_extended_vk(vk) ? KEYEVENTF_EXTENDEDKEY : 0);
    SendInput(1, &inp, sizeof(INPUT));
}

void ac_key_combo_down(const AC_KeyCombo* combo) {
    if (!combo || combo->count <= 0) return;
    int has_mod = 0, has_key = 0;
    for (int32_t i = 0; i < combo->count; i++) {
        if (is_modifier_vk(combo->vks[i])) {
            send_single_key(combo->vks[i], 0);
            has_mod = 1;
        } else {
            has_key = 1;
        }
    }
    if (has_mod && has_key) {
        Sleep(2);
    }
    for (int32_t i = 0; i < combo->count; i++) {
        if (!is_modifier_vk(combo->vks[i])) {
            send_single_key(combo->vks[i], 0);
        }
    }
}

void ac_key_combo_up(const AC_KeyCombo* combo) {
    if (!combo || combo->count <= 0) return;
    int has_mod = 0, has_key = 0;
    for (int32_t i = combo->count - 1; i >= 0; i--) {
        if (!is_modifier_vk(combo->vks[i])) {
            send_single_key(combo->vks[i], 1);
            has_key = 1;
        } else {
            has_mod = 1;
        }
    }
    if (has_mod && has_key) {
        Sleep(2);
    }
    for (int32_t i = combo->count - 1; i >= 0; i--) {
        if (is_modifier_vk(combo->vks[i])) {
            send_single_key(combo->vks[i], 1);
        }
    }
}

static int wcs_icontains(const wchar_t* haystack, const wchar_t* needle) {
    if (!needle || needle[0] == L'\0') return 1;
    if (!haystack || haystack[0] == L'\0') return 0;
    size_t nlen = wcslen(needle);
    size_t hlen = wcslen(haystack);
    if (nlen > hlen) return 0;
    for (size_t i = 0; i <= hlen - nlen; i++) {
        if (_wcsnicmp(haystack + i, needle, nlen) == 0) return 1;
    }
    return 0;
}

int32_t ac_is_foreground_match(const wchar_t* filter) {
    if (!filter || filter[0] == L'\0') return 1;
    HWND fg = GetForegroundWindow();
    if (!fg) return 0;

    wchar_t title[512];
    title[0] = L'\0';
    GetWindowTextW(fg, title, 512);
    if (wcs_icontains(title, filter)) return 1;

    DWORD pid = 0;
    GetWindowThreadProcessId(fg, &pid);
    if (pid != 0) {
        HANDLE hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
        if (hp) {
            wchar_t path[MAX_PATH];
            DWORD sz = MAX_PATH;
            if (QueryFullProcessImageNameW(hp, 0, path, &sz)) {
                const wchar_t* base = wcsrchr(path, L'\\');
                base = base ? (base + 1) : path;
                if (wcs_icontains(base, filter)) {
                    CloseHandle(hp);
                    return 1;
                }
            }
            CloseHandle(hp);
        }
    }
    return 0;
}

AC_API uint32_t AC_CALL ac_get_pixel_rgb(int32_t x, int32_t y) {
    HDC hdc = GetDC(NULL);
    if (!hdc) return 0;
    COLORREF c = GetPixel(hdc, x, y);
    ReleaseDC(NULL, hdc);
    if (c == CLR_INVALID) return 0;
    uint32_t r = GetRValue(c);
    uint32_t g = GetGValue(c);
    uint32_t b = GetBValue(c);
    return (r << 16) | (g << 8) | b;
}

int32_t ac_is_pixel_match(int32_t x, int32_t y, uint32_t target_rgb, int32_t tol) {
    uint32_t cur = ac_get_pixel_rgb(x, y);
    int32_t dr = abs((int32_t)((cur >> 16) & 0xFF) - (int32_t)((target_rgb >> 16) & 0xFF));
    int32_t dg = abs((int32_t)((cur >> 8)  & 0xFF) - (int32_t)((target_rgb >> 8)  & 0xFF));
    int32_t db = abs((int32_t)(cur & 0xFF)         - (int32_t)(target_rgb & 0xFF));
    if (tol < 0) tol = 0;
    return (dr <= tol && dg <= tol && db <= tol) ? 1 : 0;
}
