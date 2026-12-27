/* Included before every file of Wine's: small differences between Wine's headers and the MinGW-w64 ones. */
#pragma once
#include <stdarg.h>
#define COBJMACROS
#define WIDL_C_INLINE_WRAPPERS /* some of the macros for calling methods do not work in this version of the headers */
#include <windows.h>
#include <unknwn.h>
#include <wchar.h>
#include <stdio.h>
#define ARRAY_SIZE(a) (sizeof(a) / sizeof((a)[0]))
#define RtlUshortByteSwap(x) __builtin_bswap16(x)
#define RtlUlongByteSwap(x) __builtin_bswap32(x)
#undef swprintf
#define swprintf _snwprintf

/* Functions that came after Windows XP. glue.c has them. */
BOOL WINAPI xp_InitializeCriticalSectionEx(CRITICAL_SECTION *c, DWORD spin, DWORD flags);
BOOL WINAPI xp_InitOnceExecuteOnce(INIT_ONCE *o, PINIT_ONCE_FN f, void *arg, void **context);
int WINAPI xp_LCIDToLocaleName(LCID id, WCHAR *name, int size, DWORD flags);
int WINAPI xp_GetSystemDefaultLocaleName(WCHAR *name, int size);
BOOL WINAPI xp_IsValidLocaleName(const WCHAR *name);
int WINAPI xp_GetLocaleInfoEx(const WCHAR *name, LCTYPE type, WCHAR *data, int size);
wchar_t *xp_wcstok_s(wchar_t *s, const wchar_t *sep, wchar_t **next);
#define InitializeCriticalSectionEx xp_InitializeCriticalSectionEx
#define InitOnceExecuteOnce xp_InitOnceExecuteOnce
#define LCIDToLocaleName xp_LCIDToLocaleName
#define GetSystemDefaultLocaleName xp_GetSystemDefaultLocaleName
#define IsValidLocaleName xp_IsValidLocaleName
#define GetLocaleInfoEx xp_GetLocaleInfoEx
#define wcstok_s xp_wcstok_s
#define wcsdup _wcsdup
#define wcsicmp _wcsicmp
#define wcsnicmp _wcsnicmp
#define wcslwr _wcslwr
