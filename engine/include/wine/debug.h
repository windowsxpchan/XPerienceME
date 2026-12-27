/* Stands in for Wine's own header: this build writes no debug messages. */
#pragma once
#include <windows.h>
#define WINE_DEFAULT_DEBUG_CHANNEL(c) extern int dwrite_no_messages
#define WINE_DECLARE_DEBUG_CHANNEL WINE_DEFAULT_DEBUG_CHANNEL
#define TRACE(...) do { } while (0)
#define WARN TRACE
#define FIXME TRACE
#define ERR TRACE
#define WINE_MESSAGE TRACE
#define TRACE_(c) TRACE
#define WARN_(c) TRACE
#define TRACE_ON(c) 0
#define WARN_ON(c) 0
static inline const char *debugstr_fourcc(unsigned int c) { return ""; }
static inline const char *wine_dbgstr_longlong(ULONGLONG n) { return ""; }
static inline const char *debugstr_w(const WCHAR *s) { return ""; }
static inline const char *debugstr_wn(const WCHAR *s, int n) { return ""; }
static inline const char *debugstr_a(const char *s) { return ""; }
static inline const char *debugstr_an(const char *s, int n) { return ""; }
static inline const char *debugstr_guid(const GUID *g) { return ""; }
static inline const char *wine_dbgstr_rect(const RECT *r) { return ""; }
static inline const char *wine_dbg_sprintf(const char *f, ...) { return ""; }
