#ifndef AC_CORE_H
#define AC_CORE_H

#include <stdint.h>
#include <wchar.h>

#ifdef _WIN32
  #ifdef AC_CORE_EXPORTS
    #define AC_API __declspec(dllexport)
  #else
    #define AC_API __declspec(dllimport)
  #endif
  #define AC_CALL __cdecl
#else
  #define AC_API
  #define AC_CALL
#endif

#ifdef __cplusplus
extern "C" {
#endif

#define AC_MAX_KEYS_IN_COMBO 5
#define AC_MAX_HOTKEY_SLOTS  128
#define AC_MAX_ACTIONS       64
#define AC_MAX_NODES         128
#define AC_MAX_KEY_TEXT      128
#define AC_MAX_ERR_TEXT      256

typedef enum {
    AC_ACT_MOUSE_LEFT     = 0,
    AC_ACT_MOUSE_RIGHT    = 1,
    AC_ACT_MOUSE_MIDDLE   = 2,
    AC_ACT_KEY            = 3,
    AC_ACT_SCRIPT         = 4,
    AC_ACT_MOUSE_X1       = 5,
    AC_ACT_MOUSE_X2       = 6,
    AC_ACT_WHEEL_UP       = 7,
    AC_ACT_WHEEL_DOWN     = 8,
    AC_ACT_MOUSE_DBLCLICK = 9,
    AC_ACT_MOUSE_MOVE     = 10,
    AC_ACT_MOUSE_DRAG     = 11
} AC_ActionType;

typedef enum {
    AC_FREQ_MS     = 0, /* interval_n +- jitter_m ms per click */
    AC_FREQ_CPS    = 1, /* interval_n +- jitter_m clicks per sec */
    AC_FREQ_WINDOW = 2  /* within interval_n ms, random rand_min..rand_max clicks */
} AC_FreqUnit;

typedef enum {
    AC_COORD_FOLLOW = 0,
    AC_COORD_FIXED  = 1
} AC_CoordMode;

typedef enum {
    AC_STOP_MANUAL   = 0,
    AC_STOP_DURATION = 1,
    AC_STOP_COUNT    = 2
} AC_StopMode;

typedef enum {
    AC_EVT_NONE            = 0,
    AC_EVT_HOTKEY_TRIGGER  = 1, /* target_id = slot_id */
    AC_EVT_EMERGENCY_STOP  = 2, /* emergency stop pressed */
    AC_EVT_RUN_FINISHED    = 3, /* target_id = run_id */
    AC_EVT_HOTKEY_RECORDED = 4, /* recorded combo ready */
    AC_EVT_HOTKEY_RELEASE  = 5  /* hold-mode hotkey released */
} AC_EventType;

#pragma pack(push, 8)

typedef struct {
    int32_t action_type;      /* AC_ActionType */
    int32_t freq_unit;        /* AC_FreqUnit */
    double  freq_n;           /* base interval (ms) or cps or window (ms) */
    double  freq_m;           /* jitter (+- ms or +- cps) or rand_min */
    double  freq_m2;          /* rand_max (for AC_FREQ_WINDOW) */
    int32_t coord_mode;       /* AC_CoordMode */
    int32_t coord_x;
    int32_t coord_y;
    int32_t coord_x2;         /* drag end X */
    int32_t coord_y2;         /* drag end Y */
    int32_t coord_jitter;     /* random +-R px offset */
    int32_t restore_cursor;   /* 0 or 1 */
    int32_t stop_mode;        /* AC_StopMode */
    double  stop_value;       /* seconds or click count */
    int32_t hold_ms;          /* press-and-hold duration in ms */
    int32_t wait_color_on;    /* 0 or 1: wait for pixel color before step */
    int32_t wait_color_x;
    int32_t wait_color_y;
    uint32_t wait_color_rgb;  /* 0x00RRGGBB */
    int32_t wait_color_tol;   /* per-channel tolerance 0..255 */
    wchar_t key_combo[AC_MAX_KEY_TEXT]; /* e.g. L"Ctrl+Shift+A" */
    const wchar_t* script_text;         /* UTF-16 pseudo-C script */
} AC_ActionDef;

typedef struct {
    int32_t action_type;      /* AC_ActionType */
    int32_t clicks;           /* clicks in this node */
    int32_t coord_mode;       /* AC_CoordMode */
    int32_t coord_x;
    int32_t coord_y;
    int32_t coord_x2;
    int32_t coord_y2;
    int32_t coord_jitter;     /* random +-R px offset */
    int32_t restore_cursor;   /* 0 or 1 */
    double  freq_n;           /* ms per click */
    double  freq_m;           /* +- jitter ms */
    int32_t hold_ms;          /* press-and-hold duration in ms */
    int32_t max_node_ms;      /* 0 = unlimited */
    int32_t post_interval_ms; /* wait after node finishes */
    int32_t wait_color_on;
    int32_t wait_color_x;
    int32_t wait_color_y;
    uint32_t wait_color_rgb;
    int32_t wait_color_tol;
    wchar_t key_combo[AC_MAX_KEY_TEXT];
    const wchar_t* script_text;
} AC_NodeDef;

typedef struct {
    int32_t loop_count;       /* 0 = infinite */
    int32_t global_interval_ms;
    int32_t stop_mode;        /* AC_StopMode */
    double  stop_value;       /* total seconds or total clicks */
    int32_t restore_cursor;
    wchar_t target_window[AC_MAX_KEY_TEXT]; /* optional foreground window filter */
} AC_FlowConfig;

typedef struct {
    int32_t event_type;       /* AC_EventType */
    int32_t target_id;        /* binding/flow id or run_id */
    wchar_t text[AC_MAX_KEY_TEXT];
} AC_Event;

typedef struct {
    int32_t active_runs;
    int64_t total_clicks;
    int32_t emergency_stopped;
    int32_t is_recording_hotkey;
    int32_t is_recording_macro;
    int32_t wait_reason;      /* 0=normal, 1=waiting window, 2=waiting color */
} AC_GlobalStats;

typedef struct {
    int32_t valid;            /* 1 if valid, 0 if syntax error */
    int32_t error_line;
    int32_t error_col;
    wchar_t error_msg[AC_MAX_ERR_TEXT];
    wchar_t declared_hotkey[AC_MAX_KEY_TEXT]; /* extracted from line 1 hotkey("...") if any */
} AC_ScriptValidation;

typedef struct {
    int32_t action_type;      /* AC_ActionType */
    int32_t coord_x;
    int32_t coord_y;
    int32_t coord_x2;
    int32_t coord_y2;
    int32_t hold_ms;
    int32_t delay_before_ms;  /* ms elapsed since previous step */
    wchar_t key_combo[AC_MAX_KEY_TEXT];
} AC_MacroStep;

#pragma pack(pop)

/* Lifecycle */
AC_API int32_t AC_CALL ac_init(void);
AC_API void    AC_CALL ac_shutdown(void);

/* Hotkeys & Emergency Stop */
AC_API int32_t AC_CALL ac_set_emergency_hotkeys(const wchar_t* primary_combo, int32_t enable_f12_backup);
AC_API int32_t AC_CALL ac_register_hotkey(int32_t slot_id, const wchar_t* combo_text, int32_t hold_mode);
AC_API void    AC_CALL ac_unregister_hotkey(int32_t slot_id);
AC_API void    AC_CALL ac_clear_hotkeys(void);
AC_API int32_t AC_CALL ac_validate_combo(const wchar_t* combo_text);
AC_API void    AC_CALL ac_begin_hotkey_record(void);
AC_API void    AC_CALL ac_cancel_hotkey_record(void);

/* Macro Recorder */
AC_API void    AC_CALL ac_begin_macro_record(void);
AC_API void    AC_CALL ac_stop_macro_record(void);
AC_API int32_t AC_CALL ac_poll_macro_step(AC_MacroStep* out_step);

/* Execution: Basic Parallel Binding */
AC_API int32_t AC_CALL ac_start_binding(int32_t binding_id, const wchar_t* target_window, const AC_ActionDef* actions, int32_t action_count);
AC_API void    AC_CALL ac_stop_run(int32_t run_id);

/* Execution: Node Sequence Flow */
AC_API int32_t AC_CALL ac_start_flow(int32_t flow_id, const AC_FlowConfig* cfg, const AC_NodeDef* nodes, int32_t node_count);

/* Emergency Stop & Status */
AC_API void    AC_CALL ac_emergency_stop_all(void);
AC_API void    AC_CALL ac_clear_emergency_flag(void);
AC_API int32_t AC_CALL ac_is_run_active(int32_t run_id);
AC_API void    AC_CALL ac_get_stats(AC_GlobalStats* out_stats);
AC_API void    AC_CALL ac_reset_click_count(void);
AC_API int32_t AC_CALL ac_poll_event(AC_Event* out_event);

/* Input, Cursor, Pixel & Window Utilities */
AC_API void     AC_CALL ac_get_cursor_pos(int32_t* out_x, int32_t* out_y);
AC_API void     AC_CALL ac_set_cursor_pos(int32_t x, int32_t y);
AC_API uint32_t AC_CALL ac_get_pixel_rgb(int32_t x, int32_t y);
AC_API int32_t  AC_CALL ac_test_action(const AC_ActionDef* act);
AC_API int32_t  AC_CALL ac_test_click(int32_t action_type, int32_t x, int32_t y, int32_t use_fixed, int32_t restore_cursor, int32_t hold_ms);

/* Pseudo-C Script Engine */
AC_API void    AC_CALL ac_script_validate(const wchar_t* script_text, AC_ScriptValidation* out_res);
AC_API int32_t AC_CALL ac_script_run_sync(const wchar_t* script_text, int32_t max_steps, AC_ScriptValidation* out_res);

#ifdef __cplusplus
}
#endif

#endif /* AC_CORE_H */
