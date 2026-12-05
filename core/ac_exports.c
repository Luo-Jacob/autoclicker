#include "ac_internal.h"
#include <string.h>

void ac_engine_init(void);
void ac_engine_shutdown(void);
int32_t ac_is_recording_hotkey_internal(void);

static volatile LONG g_core_inited = 0;

AC_API int32_t AC_CALL ac_init(void) {
    if (InterlockedCompareExchange(&g_core_inited, 1, 0) != 0) {
        return 1;
    }
    ac_events_init();
    ac_engine_init();
    if (!ac_hotkey_start()) {
        ac_engine_shutdown();
        ac_events_shutdown();
        InterlockedExchange(&g_core_inited, 0);
        return 0;
    }
    return 1;
}

AC_API void AC_CALL ac_shutdown(void) {
    if (InterlockedCompareExchange(&g_core_inited, 0, 1) != 1) {
        return;
    }
    ac_hotkey_stop();
    ac_engine_shutdown();
    ac_events_shutdown();
}

AC_API void AC_CALL ac_get_stats(AC_GlobalStats* out_stats) {
    if (!out_stats) return;
    out_stats->active_runs = (int32_t)InterlockedCompareExchange(&g_active_runs, 0, 0);
    out_stats->total_clicks = (int64_t)InterlockedCompareExchange64(&g_total_clicks, 0, 0);
    out_stats->emergency_stopped = (int32_t)InterlockedCompareExchange(&g_emergency_flag, 0, 0);
    out_stats->is_recording_hotkey = ac_is_recording_hotkey_internal();
    out_stats->is_recording_macro = ac_is_recording_macro_internal();
    out_stats->wait_reason = (int32_t)InterlockedCompareExchange(&g_wait_reason, 0, 0);
}

AC_API void AC_CALL ac_reset_click_count(void) {
    InterlockedExchange64(&g_total_clicks, 0);
}

AC_API void AC_CALL ac_get_cursor_pos(int32_t* out_x, int32_t* out_y) {
    POINT pt = {0, 0};
    GetCursorPos(&pt);
    if (out_x) *out_x = pt.x;
    if (out_y) *out_y = pt.y;
}

AC_API void AC_CALL ac_set_cursor_pos(int32_t x, int32_t y) {
    SetCursorPos(x, y);
}

AC_API int32_t AC_CALL ac_test_click(int32_t action_type, int32_t x, int32_t y, int32_t use_fixed, int32_t restore_cursor, int32_t hold_ms) {
    POINT orig = {0, 0};
    int32_t moved = 0;
    ac_mouse_down(action_type, use_fixed, x, y, restore_cursor, &orig, &moved);
    Sleep(hold_ms > 0 ? (DWORD)hold_ms : 10);
    ac_mouse_up(action_type, restore_cursor, orig, moved);
    InterlockedIncrement64(&g_total_clicks);
    return 1;
}

BOOL APIENTRY DllMain(HMODULE hModule, DWORD ul_reason_for_call, LPVOID lpReserved) {
    (void)hModule;
    (void)lpReserved;
    if (ul_reason_for_call == DLL_PROCESS_DETACH) {
        ac_shutdown();
    }
    return TRUE;
}
