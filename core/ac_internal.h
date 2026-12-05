#ifndef AC_INTERNAL_H
#define AC_INTERNAL_H

#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include "ac_core.h"

/* Event queue */
void ac_events_init(void);
void ac_events_shutdown(void);
void ac_push_event(int32_t event_type, int32_t target_id, const wchar_t* text);

/* Input & Key Parsing */
typedef struct {
    uint16_t vks[AC_MAX_KEYS_IN_COMBO];
    int32_t  count;
} AC_KeyCombo;

int32_t  ac_parse_combo(const wchar_t* text, AC_KeyCombo* out_combo);
void     ac_format_combo(const uint16_t* vks, int32_t count, wchar_t* out_buf, int32_t buf_len);
uint16_t ac_normalize_vk(uint16_t vk);

void ac_mouse_down(int32_t button, int32_t use_fixed, int32_t x, int32_t y, int32_t restore_cursor, POINT* out_orig_pt, int32_t* out_moved);
void ac_mouse_up(int32_t button, int32_t restore_cursor, POINT orig_pt, int32_t moved);
void ac_mouse_move_to(int32_t x, int32_t y);
void ac_wheel_delta(int32_t delta);
void ac_key_combo_down(const AC_KeyCombo* combo);
void ac_key_combo_up(const AC_KeyCombo* combo);

/* Window & Pixel helpers */
int32_t ac_is_foreground_match(const wchar_t* filter);
int32_t ac_is_pixel_match(int32_t x, int32_t y, uint32_t target_rgb, int32_t tol);

/* Interruptible timing & engine state */
extern volatile LONG g_emergency_flag;
extern volatile LONG g_active_runs;
extern volatile LONG g_wait_reason;
extern volatile LONG64 g_total_clicks;
extern HANDLE g_global_stop_event;

int32_t ac_interruptible_wait(HANDLE stop_event, double ms);
double  ac_rand_unit(uint32_t* state);
int32_t ac_rand_int(uint32_t* state, int32_t lo, int32_t hi);

/* Hotkey & Macro subsystem */
int32_t ac_hotkey_start(void);
void    ac_hotkey_stop(void);
int32_t ac_is_recording_hotkey_internal(void);
int32_t ac_is_recording_macro_internal(void);

/* Script execution inside an action/node/sync */
int32_t ac_script_exec_internal(const wchar_t* script_text, int32_t max_steps, HANDLE stop_event, AC_ScriptValidation* out_res);

#endif /* AC_INTERNAL_H */
