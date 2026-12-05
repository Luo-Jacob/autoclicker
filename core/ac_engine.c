#include "ac_internal.h"
#include <stdlib.h>
#include <string.h>
#include <math.h>

volatile LONG   g_emergency_flag = 0;
volatile LONG   g_active_runs    = 0;
volatile LONG   g_wait_reason    = 0;
volatile LONG64 g_total_clicks   = 0;
HANDLE          g_global_stop_event = NULL;

static LARGE_INTEGER g_qpc_freq;
static int32_t g_qpc_inited = 0;

static void ensure_qpc(void) {
    if (!g_qpc_inited) {
        QueryPerformanceFrequency(&g_qpc_freq);
        g_qpc_inited = 1;
    }
}

static double now_ms(void) {
    ensure_qpc();
    LARGE_INTEGER cnt;
    QueryPerformanceCounter(&cnt);
    return (double)cnt.QuadPart * 1000.0 / (double)g_qpc_freq.QuadPart;
}

double ac_rand_unit(uint32_t* state) {
    uint32_t x = *state;
    if (x == 0) x = 2463534242u;
    x ^= x << 13;
    x ^= x >> 17;
    x ^= x << 5;
    *state = x;
    return (double)(x & 0xFFFFFFu) / (double)0x1000000u;
}

int32_t ac_rand_int(uint32_t* state, int32_t lo, int32_t hi) {
    if (hi <= lo) return lo;
    uint32_t span = (uint32_t)(hi - lo + 1);
    double u = ac_rand_unit(state);
    int32_t v = lo + (int32_t)(u * (double)span);
    if (v > hi) v = hi;
    return v;
}

int32_t ac_interruptible_wait(HANDLE stop_event, double ms) {
    if (InterlockedCompareExchange(&g_emergency_flag, 1, 1) == 1) return 1;
    if (ms <= 0.0) {
        if (stop_event && WaitForSingleObject(stop_event, 0) == WAIT_OBJECT_0) return 1;
        if (g_global_stop_event && WaitForSingleObject(g_global_stop_event, 0) == WAIT_OBJECT_0) return 1;
        return 0;
    }

    HANDLE handles[2];
    DWORD hcount = 0;
    if (stop_event) handles[hcount++] = stop_event;
    if (g_global_stop_event) handles[hcount++] = g_global_stop_event;

    double target = now_ms() + ms;
    while (1) {
        if (InterlockedCompareExchange(&g_emergency_flag, 1, 1) == 1) return 1;
        double rem = target - now_ms();
        if (rem <= 0.0) return 0;

        if (rem > 2.0) {
            DWORD wait_ms = (DWORD)(rem - 1.5);
            if (wait_ms > 50) wait_ms = 50;
            if (hcount > 0) {
                DWORD r = WaitForMultipleObjects(hcount, handles, FALSE, wait_ms);
                if (r != WAIT_TIMEOUT) return 1;
            } else {
                Sleep(wait_ms);
            }
        } else {
            if (hcount > 0) {
                DWORD r = WaitForMultipleObjects(hcount, handles, FALSE, 0);
                if (r != WAIT_TIMEOUT) return 1;
            }
            YieldProcessor();
        }
    }
}

static int32_t wait_for_conditions(
    const wchar_t* target_window,
    int32_t wait_color_on,
    int32_t wx,
    int32_t wy,
    uint32_t wrgb,
    int32_t wtol,
    HANDLE stop_event)
{
    while (target_window && target_window[0] != L'\0' && !ac_is_foreground_match(target_window)) {
        InterlockedExchange(&g_wait_reason, 1);
        if (ac_interruptible_wait(stop_event, 60.0)) {
            InterlockedExchange(&g_wait_reason, 0);
            return 1;
        }
    }
    while (wait_color_on && !ac_is_pixel_match(wx, wy, wrgb, wtol)) {
        InterlockedExchange(&g_wait_reason, 2);
        if (ac_interruptible_wait(stop_event, 30.0)) {
            InterlockedExchange(&g_wait_reason, 0);
            return 1;
        }
    }
    InterlockedExchange(&g_wait_reason, 0);
    return ac_interruptible_wait(stop_event, 0.0);
}

/* Execute a single click/key/script/move/drag step; returns 1 if stopped during hold */
static int32_t execute_single_step(
    int32_t action_type,
    int32_t coord_mode,
    int32_t coord_x,
    int32_t coord_y,
    int32_t coord_x2,
    int32_t coord_y2,
    int32_t coord_jitter,
    int32_t restore_cursor,
    int32_t hold_ms,
    const AC_KeyCombo* key_combo,
    const wchar_t* script_text,
    uint32_t* rng,
    HANDLE stop_event)
{
    if (action_type == AC_ACT_SCRIPT) {
        if (script_text && script_text[0] != L'\0') {
            ac_script_exec_internal(script_text, 1000000, stop_event, NULL);
        }
        return ac_interruptible_wait(stop_event, 0.0);
    }

    if (action_type == AC_ACT_KEY) {
        if (key_combo && key_combo->count > 0) {
            ac_key_combo_down(key_combo);
            int32_t stopped = ac_interruptible_wait(stop_event, hold_ms > 0 ? (double)hold_ms : 12.0);
            ac_key_combo_up(key_combo);
            InterlockedIncrement64(&g_total_clicks);
            return stopped;
        }
        return 0;
    }

    int32_t use_fixed = (coord_mode == AC_COORD_FIXED) ? 1 : 0;
    int32_t tx = coord_x;
    int32_t ty = coord_y;
    if (use_fixed && coord_jitter > 0 && rng) {
        tx += ac_rand_int(rng, -coord_jitter, coord_jitter);
        ty += ac_rand_int(rng, -coord_jitter, coord_jitter);
    }

    if (action_type == AC_ACT_MOUSE_MOVE) {
        if (use_fixed) ac_mouse_move_to(tx, ty);
        InterlockedIncrement64(&g_total_clicks);
        return ac_interruptible_wait(stop_event, 0.0);
    }

    if (action_type == AC_ACT_MOUSE_DRAG) {
        POINT orig_pt = {0, 0};
        int32_t moved = 0;
        if (!use_fixed) {
            GetCursorPos(&orig_pt);
            tx = orig_pt.x;
            ty = orig_pt.y;
        }
        ac_mouse_down(AC_ACT_MOUSE_LEFT, 1, tx, ty, restore_cursor, &orig_pt, &moved);
        int32_t steps = 12;
        double dur = hold_ms > 20 ? (double)hold_ms : 180.0;
        double step_ms = dur / (double)steps;
        int32_t stopped = 0;
        for (int32_t s = 1; s <= steps; s++) {
            if (ac_interruptible_wait(stop_event, step_ms)) { stopped = 1; break; }
            int32_t nx = tx + (coord_x2 - tx) * s / steps;
            int32_t ny = ty + (coord_y2 - ty) * s / steps;
            ac_mouse_move_to(nx, ny);
        }
        ac_mouse_up(AC_ACT_MOUSE_LEFT, restore_cursor, orig_pt, moved);
        InterlockedIncrement64(&g_total_clicks);
        return stopped;
    }

    if (action_type == AC_ACT_MOUSE_DBLCLICK) {
        POINT orig_pt = {0, 0};
        int32_t moved = 0;
        ac_mouse_down(AC_ACT_MOUSE_LEFT, use_fixed, tx, ty, restore_cursor, &orig_pt, &moved);
        int32_t stopped = ac_interruptible_wait(stop_event, 10.0);
        ac_mouse_up(AC_ACT_MOUSE_LEFT, 0, orig_pt, 0);
        if (!stopped) stopped = ac_interruptible_wait(stop_event, 35.0);
        if (!stopped) {
            ac_mouse_down(AC_ACT_MOUSE_LEFT, use_fixed, tx, ty, 0, NULL, NULL);
            stopped = ac_interruptible_wait(stop_event, 10.0);
            ac_mouse_up(AC_ACT_MOUSE_LEFT, restore_cursor, orig_pt, moved);
        } else if (restore_cursor && moved) {
            SetCursorPos(orig_pt.x, orig_pt.y);
        }
        InterlockedIncrement64(&g_total_clicks);
        return stopped;
    }

    /* Mouse left / right / middle / X1 / X2 / wheel */
    POINT orig_pt = {0, 0};
    int32_t moved = 0;
    ac_mouse_down(action_type, use_fixed, tx, ty, restore_cursor, &orig_pt, &moved);
    int32_t stopped = ac_interruptible_wait(stop_event, hold_ms > 0 ? (double)hold_ms : 8.0);
    ac_mouse_up(action_type, restore_cursor, orig_pt, moved);
    InterlockedIncrement64(&g_total_clicks);
    return stopped;
}

/* ---- Run Management ---- */
#define AC_MAX_RUNS 64

typedef struct {
    int32_t      active;
    int32_t      run_id;
    HANDLE       stop_event;
    HANDLE       supervisor_thread;
    volatile LONG remaining_workers;
} RunSlot;

static CRITICAL_SECTION g_run_cs;
static int32_t g_run_cs_inited = 0;
static RunSlot g_runs[AC_MAX_RUNS];
static volatile LONG g_next_run_id = 1;

void ac_engine_init(void) {
    if (!g_run_cs_inited) {
        InitializeCriticalSection(&g_run_cs);
        g_run_cs_inited = 1;
    }
    memset(g_runs, 0, sizeof(g_runs));
    if (!g_global_stop_event) {
        g_global_stop_event = CreateEventW(NULL, TRUE, FALSE, NULL);
    }
}

void ac_engine_shutdown(void) {
    ac_emergency_stop_all();
    for (int i = 0; i < 40; i++) {
        if (InterlockedCompareExchange(&g_active_runs, 0, 0) == 0) break;
        Sleep(25);
    }
    if (g_global_stop_event) {
        CloseHandle(g_global_stop_event);
        g_global_stop_event = NULL;
    }
    if (g_run_cs_inited) {
        DeleteCriticalSection(&g_run_cs);
        g_run_cs_inited = 0;
    }
}

static RunSlot* alloc_run_slot(int32_t desired_id) {
    EnterCriticalSection(&g_run_cs);
    RunSlot* found = NULL;
    for (int i = 0; i < AC_MAX_RUNS; i++) {
        if (!g_runs[i].active) {
            found = &g_runs[i];
            break;
        }
    }
    if (found) {
        memset(found, 0, sizeof(*found));
        found->active = 1;
        found->run_id = desired_id > 0 ? desired_id : InterlockedIncrement(&g_next_run_id);
        found->stop_event = CreateEventW(NULL, TRUE, FALSE, NULL);
        InterlockedIncrement(&g_active_runs);
    }
    LeaveCriticalSection(&g_run_cs);
    return found;
}

static void finish_run_worker(RunSlot* run) {
    if (InterlockedDecrement(&run->remaining_workers) == 0) {
        int32_t rid = run->run_id;
        EnterCriticalSection(&g_run_cs);
        if (run->stop_event) {
            CloseHandle(run->stop_event);
            run->stop_event = NULL;
        }
        run->active = 0;
        LeaveCriticalSection(&g_run_cs);
        InterlockedDecrement(&g_active_runs);
        ac_push_event(AC_EVT_RUN_FINISHED, rid, NULL);
    }
}

/* ---- Basic Binding Worker ---- */
typedef struct {
    RunSlot*     run;
    AC_ActionDef action;
    wchar_t*     script_copy;
    wchar_t      target_window[AC_MAX_KEY_TEXT];
    uint32_t     rng;
} ActionWorkerCtx;

static double compute_action_delay(const AC_ActionDef* a, uint32_t* rng) {
    if (a->freq_unit == AC_FREQ_CPS) {
        double cps = a->freq_n;
        if (a->freq_m > 0.0) {
            cps += (ac_rand_unit(rng) * 2.0 - 1.0) * a->freq_m;
        }
        if (cps < 0.05) cps = 0.05;
        return 1000.0 / cps;
    }
    /* AC_FREQ_MS */
    double base = a->freq_n;
    if (a->freq_m > 0.0) {
        base += (ac_rand_unit(rng) * 2.0 - 1.0) * a->freq_m;
    }
    return base < 1.0 ? 1.0 : base;
}

static DWORD WINAPI action_worker_proc(LPVOID param) {
    ActionWorkerCtx* ctx = (ActionWorkerCtx*)param;
    RunSlot* run = ctx->run;
    AC_ActionDef a = ctx->action;
    AC_KeyCombo combo;
    memset(&combo, 0, sizeof(combo));
    if (a.action_type == AC_ACT_KEY) {
        ac_parse_combo(a.key_combo, &combo);
    }

    double start_t = now_ms();
    int64_t clicks = 0;

    if (a.action_type == AC_ACT_SCRIPT) {
        if (!wait_for_conditions(ctx->target_window, a.wait_color_on, a.wait_color_x, a.wait_color_y, a.wait_color_rgb, a.wait_color_tol, run->stop_event)) {
            execute_single_step(AC_ACT_SCRIPT, 0, 0, 0, 0, 0, 0, 0, 0, NULL, ctx->script_copy, &ctx->rng, run->stop_event);
        }
        SetEvent(run->stop_event);
    } else if (a.freq_unit == AC_FREQ_WINDOW) {
        /* Spread random count(freq_m..freq_m2) across freq_n ms window */
        double win_ms = a.freq_n > 10.0 ? a.freq_n : 1000.0;
        int32_t lo = (int32_t)a.freq_m;
        int32_t hi = (int32_t)a.freq_m2;
        if (lo < 0) lo = 0;
        if (hi < lo) hi = lo;

        while (1) {
            if (ac_interruptible_wait(run->stop_event, 0.0)) break;
            if (a.stop_mode == AC_STOP_DURATION && (now_ms() - start_t) >= a.stop_value * 1000.0) {
                SetEvent(run->stop_event);
                break;
            }
            if (a.stop_mode == AC_STOP_COUNT && clicks >= (int64_t)a.stop_value) {
                SetEvent(run->stop_event);
                break;
            }

            int32_t n = ac_rand_int(&ctx->rng, lo, hi);
            if (n <= 0) {
                if (ac_interruptible_wait(run->stop_event, win_ms)) break;
                continue;
            }
            double slice = win_ms / (double)n;
            for (int32_t k = 0; k < n; k++) {
                if (ac_interruptible_wait(run->stop_event, 0.0)) break;
                if (a.stop_mode == AC_STOP_DURATION && (now_ms() - start_t) >= a.stop_value * 1000.0) {
                    SetEvent(run->stop_event);
                    break;
                }
                if (a.stop_mode == AC_STOP_COUNT && clicks >= (int64_t)a.stop_value) {
                    SetEvent(run->stop_event);
                    break;
                }
                double jitter = ac_rand_unit(&ctx->rng) * slice * 0.6;
                if (ac_interruptible_wait(run->stop_event, jitter)) break;
                if (wait_for_conditions(ctx->target_window, a.wait_color_on, a.wait_color_x, a.wait_color_y, a.wait_color_rgb, a.wait_color_tol, run->stop_event)) {
                    break;
                }
                if (execute_single_step(a.action_type, a.coord_mode, a.coord_x, a.coord_y, a.coord_x2, a.coord_y2, a.coord_jitter, a.restore_cursor, a.hold_ms, &combo, NULL, &ctx->rng, run->stop_event)) {
                    break;
                }
                clicks++;
                double rem_slice = slice - jitter;
                if (rem_slice > 1.0) {
                    if (ac_interruptible_wait(run->stop_event, rem_slice)) break;
                }
            }
        }
    } else {
        while (1) {
            if (ac_interruptible_wait(run->stop_event, 0.0)) break;
            if (a.stop_mode == AC_STOP_DURATION && (now_ms() - start_t) >= a.stop_value * 1000.0) {
                SetEvent(run->stop_event);
                break;
            }
            if (a.stop_mode == AC_STOP_COUNT && clicks >= (int64_t)a.stop_value) {
                SetEvent(run->stop_event);
                break;
            }
            if (wait_for_conditions(ctx->target_window, a.wait_color_on, a.wait_color_x, a.wait_color_y, a.wait_color_rgb, a.wait_color_tol, run->stop_event)) {
                break;
            }
            if (execute_single_step(a.action_type, a.coord_mode, a.coord_x, a.coord_y, a.coord_x2, a.coord_y2, a.coord_jitter, a.restore_cursor, a.hold_ms, &combo, NULL, &ctx->rng, run->stop_event)) {
                break;
            }
            clicks++;
            if (a.stop_mode == AC_STOP_COUNT && clicks >= (int64_t)a.stop_value) {
                SetEvent(run->stop_event);
                break;
            }
            double delay = compute_action_delay(&a, &ctx->rng);
            if (ac_interruptible_wait(run->stop_event, delay)) break;
        }
    }

    if (ctx->script_copy) free(ctx->script_copy);
    free(ctx);
    finish_run_worker(run);
    return 0;
}

AC_API int32_t AC_CALL ac_start_binding(int32_t binding_id, const wchar_t* target_window, const AC_ActionDef* actions, int32_t action_count) {
    if (!actions || action_count <= 0 || action_count > AC_MAX_ACTIONS) return 0;
    InterlockedExchange(&g_emergency_flag, 0);
    if (g_global_stop_event) ResetEvent(g_global_stop_event);

    RunSlot* run = alloc_run_slot(binding_id);
    if (!run) return 0;
    run->remaining_workers = action_count;

    uint32_t seed_base = (uint32_t)GetTickCount64();
    for (int32_t i = 0; i < action_count; i++) {
        ActionWorkerCtx* ctx = (ActionWorkerCtx*)calloc(1, sizeof(ActionWorkerCtx));
        if (!ctx) {
            finish_run_worker(run);
            continue;
        }
        ctx->run = run;
        ctx->action = actions[i];
        ctx->rng = seed_base ^ (uint32_t)(i * 2654435761u + 1);
        if (target_window) {
            wcsncpy_s(ctx->target_window, AC_MAX_KEY_TEXT, target_window, _TRUNCATE);
        }
        if (actions[i].script_text) {
            ctx->script_copy = _wcsdup(actions[i].script_text);
        }
        HANDLE th = CreateThread(NULL, 0, action_worker_proc, ctx, 0, NULL);
        if (th) {
            CloseHandle(th);
        } else {
            if (ctx->script_copy) free(ctx->script_copy);
            free(ctx);
            finish_run_worker(run);
        }
    }
    return run->run_id;
}

/* ---- Node Flow Worker ---- */
typedef struct {
    RunSlot*      run;
    AC_FlowConfig cfg;
    AC_NodeDef*   nodes;
    wchar_t**     scripts;
    int32_t       node_count;
    uint32_t      rng;
} FlowWorkerCtx;

static DWORD WINAPI flow_worker_proc(LPVOID param) {
    FlowWorkerCtx* ctx = (FlowWorkerCtx*)param;
    RunSlot* run = ctx->run;
    AC_FlowConfig cfg = ctx->cfg;
    double flow_start = now_ms();
    int64_t total_clicks = 0;
    int32_t loop_idx = 0;

    while (cfg.loop_count == 0 || loop_idx < cfg.loop_count) {
        if (ac_interruptible_wait(run->stop_event, 0.0)) break;
        if (cfg.stop_mode == AC_STOP_DURATION && (now_ms() - flow_start) >= cfg.stop_value * 1000.0) break;
        if (cfg.stop_mode == AC_STOP_COUNT && total_clicks >= (int64_t)cfg.stop_value) break;

        for (int32_t ni = 0; ni < ctx->node_count; ni++) {
            if (ac_interruptible_wait(run->stop_event, 0.0)) goto done;
            AC_NodeDef* nd = &ctx->nodes[ni];
            AC_KeyCombo combo;
            memset(&combo, 0, sizeof(combo));
            if (nd->action_type == AC_ACT_KEY) {
                ac_parse_combo(nd->key_combo, &combo);
            }

            double node_start = now_ms();
            int32_t n_clicks = nd->clicks > 0 ? nd->clicks : 1;

            if (nd->action_type == AC_ACT_SCRIPT) {
                if (!wait_for_conditions(cfg.target_window, nd->wait_color_on, nd->wait_color_x, nd->wait_color_y, nd->wait_color_rgb, nd->wait_color_tol, run->stop_event)) {
                    execute_single_step(AC_ACT_SCRIPT, 0, 0, 0, 0, 0, 0, 0, 0, NULL, ctx->scripts[ni], &ctx->rng, run->stop_event);
                }
            } else {
                for (int32_t c = 0; c < n_clicks; c++) {
                    if (ac_interruptible_wait(run->stop_event, 0.0)) goto done;
                    if (cfg.stop_mode == AC_STOP_DURATION && (now_ms() - flow_start) >= cfg.stop_value * 1000.0) goto done;
                    if (cfg.stop_mode == AC_STOP_COUNT && total_clicks >= (int64_t)cfg.stop_value) goto done;
                    if (nd->max_node_ms > 0 && (now_ms() - node_start) >= (double)nd->max_node_ms) break;

                    if (wait_for_conditions(cfg.target_window, nd->wait_color_on, nd->wait_color_x, nd->wait_color_y, nd->wait_color_rgb, nd->wait_color_tol, run->stop_event)) {
                        goto done;
                    }
                    if (execute_single_step(nd->action_type, nd->coord_mode, nd->coord_x, nd->coord_y, nd->coord_x2, nd->coord_y2, nd->coord_jitter,
                                            nd->restore_cursor || cfg.restore_cursor, nd->hold_ms, &combo, NULL, &ctx->rng, run->stop_event)) {
                        goto done;
                    }
                    total_clicks++;

                    if (c + 1 < n_clicks) {
                        double delay = nd->freq_n;
                        if (nd->freq_m > 0.0) {
                            delay += (ac_rand_unit(&ctx->rng) * 2.0 - 1.0) * nd->freq_m;
                        }
                        if (delay < 1.0) delay = 1.0;
                        if (ac_interruptible_wait(run->stop_event, delay)) goto done;
                    }
                }
            }

            if (nd->post_interval_ms > 0) {
                if (ac_interruptible_wait(run->stop_event, (double)nd->post_interval_ms)) goto done;
            }
        }

        loop_idx++;
        if ((cfg.loop_count == 0 || loop_idx < cfg.loop_count) && cfg.global_interval_ms > 0) {
            if (ac_interruptible_wait(run->stop_event, (double)cfg.global_interval_ms)) break;
        }
    }

done:
    for (int32_t i = 0; i < ctx->node_count; i++) {
        if (ctx->scripts[i]) free(ctx->scripts[i]);
    }
    free(ctx->scripts);
    free(ctx->nodes);
    free(ctx);
    finish_run_worker(run);
    return 0;
}

AC_API int32_t AC_CALL ac_start_flow(int32_t flow_id, const AC_FlowConfig* cfg, const AC_NodeDef* nodes, int32_t node_count) {
    if (!cfg || !nodes || node_count <= 0 || node_count > AC_MAX_NODES) return 0;
    InterlockedExchange(&g_emergency_flag, 0);
    if (g_global_stop_event) ResetEvent(g_global_stop_event);

    RunSlot* run = alloc_run_slot(flow_id);
    if (!run) return 0;
    run->remaining_workers = 1;

    FlowWorkerCtx* ctx = (FlowWorkerCtx*)calloc(1, sizeof(FlowWorkerCtx));
    if (!ctx) {
        finish_run_worker(run);
        return 0;
    }
    ctx->run = run;
    ctx->cfg = *cfg;
    ctx->node_count = node_count;
    ctx->rng = (uint32_t)GetTickCount64();
    ctx->nodes = (AC_NodeDef*)calloc((size_t)node_count, sizeof(AC_NodeDef));
    ctx->scripts = (wchar_t**)calloc((size_t)node_count, sizeof(wchar_t*));
    for (int32_t i = 0; i < node_count; i++) {
        ctx->nodes[i] = nodes[i];
        if (nodes[i].script_text) {
            ctx->scripts[i] = _wcsdup(nodes[i].script_text);
        }
    }

    HANDLE th = CreateThread(NULL, 0, flow_worker_proc, ctx, 0, NULL);
    if (th) {
        CloseHandle(th);
    } else {
        for (int32_t i = 0; i < node_count; i++) if (ctx->scripts[i]) free(ctx->scripts[i]);
        free(ctx->scripts);
        free(ctx->nodes);
        free(ctx);
        finish_run_worker(run);
        return 0;
    }
    return run->run_id;
}

AC_API void AC_CALL ac_stop_run(int32_t run_id) {
    if (!g_run_cs_inited) return;
    EnterCriticalSection(&g_run_cs);
    for (int i = 0; i < AC_MAX_RUNS; i++) {
        if (g_runs[i].active && g_runs[i].run_id == run_id) {
            if (g_runs[i].stop_event) SetEvent(g_runs[i].stop_event);
        }
    }
    LeaveCriticalSection(&g_run_cs);
}

AC_API void AC_CALL ac_emergency_stop_all(void) {
    InterlockedExchange(&g_emergency_flag, 1);
    if (g_global_stop_event) SetEvent(g_global_stop_event);
    if (g_run_cs_inited) {
        EnterCriticalSection(&g_run_cs);
        for (int i = 0; i < AC_MAX_RUNS; i++) {
            if (g_runs[i].active && g_runs[i].stop_event) {
                SetEvent(g_runs[i].stop_event);
            }
        }
        LeaveCriticalSection(&g_run_cs);
    }
}

AC_API void AC_CALL ac_clear_emergency_flag(void) {
    InterlockedExchange(&g_emergency_flag, 0);
    if (g_global_stop_event) ResetEvent(g_global_stop_event);
}

AC_API int32_t AC_CALL ac_is_run_active(int32_t run_id) {
    if (!g_run_cs_inited) return 0;
    int32_t res = 0;
    EnterCriticalSection(&g_run_cs);
    for (int i = 0; i < AC_MAX_RUNS; i++) {
        if (g_runs[i].active && g_runs[i].run_id == run_id) {
            res = 1;
            break;
        }
    }
    LeaveCriticalSection(&g_run_cs);
    return res;
}

AC_API int32_t AC_CALL ac_test_action(const AC_ActionDef* act) {
    if (!act) return 0;
    AC_KeyCombo combo;
    memset(&combo, 0, sizeof(combo));
    if (act->action_type == AC_ACT_KEY) {
        if (!ac_parse_combo(act->key_combo, &combo)) return 0;
    }
    uint32_t rng = (uint32_t)GetTickCount64();
    execute_single_step(act->action_type, act->coord_mode, act->coord_x, act->coord_y,
                        act->coord_x2, act->coord_y2, act->coord_jitter,
                        act->restore_cursor, act->hold_ms, &combo, act->script_text, &rng, NULL);
    return 1;
}
