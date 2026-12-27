/* What Wine's DirectWrite and FreeType need to live together in one file for Windows XP. MIT license, like the rest of XPerienceME. */
#include "xp.h"
#include <string.h>
#include "wine/unixlib.h"
#include "dlfcn.h"
#include <ft2build.h>
#include FT_FREETYPE_H
#include FT_GLYPH_H
#include FT_OUTLINE_H
#include FT_SIZES_H
#include FT_TRUETYPE_TABLES_H

/* FreeType's library object is shared by every font, and the browser draws text from several threads. */
static CRITICAL_SECTION cs; static LONG ready;
NTSTATUS call_freetype(unsigned int which, void *args)
{
    NTSTATUS s; if (!ready) { InitializeCriticalSection(&cs); ready = 1; } /* the first call comes from DllMain, before other threads can get here */
    EnterCriticalSection(&cs); s = __wine_unix_call_funcs[which](args); LeaveCriticalSection(&cs); return s;
}

#define F(n) { #n, (void *)n }
static const struct { const char *name; void *f; } list[] = {
    F(FT_Activate_Size), F(FT_Done_Face), F(FT_Done_FreeType), F(FT_Done_Glyph), F(FT_Done_Size), F(FT_Get_First_Char), F(FT_Get_Glyph), F(FT_Get_Kerning), F(FT_Get_Sfnt_Table),
    F(FT_Glyph_Copy), F(FT_Glyph_Get_CBox), F(FT_Glyph_Transform), F(FT_Init_FreeType), F(FT_Library_Version), F(FT_Load_Glyph), F(FT_Matrix_Multiply), F(FT_MulDiv), F(FT_New_Memory_Face),
    F(FT_New_Size), F(FT_Outline_Copy), F(FT_Outline_Decompose), F(FT_Outline_Done), F(FT_Outline_Embolden), F(FT_Outline_EmboldenXY), F(FT_Outline_Get_Bitmap), F(FT_Outline_New),
    F(FT_Outline_Transform), F(FT_Outline_Translate), F(FT_Set_Pixel_Sizes) };
void *dlsym(void *h, const char *name) { unsigned i; for (i = 0; i < sizeof(list) / sizeof(list[0]); i++) if (!strcmp(list[i].name, name)) return list[i].f; return 0; }

/* Windows XP cannot say which file a font in use came from, so the browser's request for that is refused. */
BOOL WINAPI GetFontRealizationInfo(HDC dc, void *info) { return FALSE; }
BOOL WINAPI GetFontFileInfo(DWORD id, DWORD index, void *info, SIZE_T size, SIZE_T *needed) { return FALSE; }
BOOL WINAPI GetFontFileData(DWORD id, DWORD index, UINT64 offset, void *data, SIZE_T size) { return FALSE; }

/* ---- functions that came after Windows XP ---- */
const IID IID_IUnknown = { 0, 0, 0, { 0xC0, 0, 0, 0, 0, 0, 0, 0x46 } };
BOOL WINAPI InitializeCriticalSectionEx(CRITICAL_SECTION *c, DWORD spin, DWORD flags) { return InitializeCriticalSectionAndSpinCount(c, spin); }
BOOL WINAPI InitOnceExecuteOnce(INIT_ONCE *o, PINIT_ONCE_FN f, void *arg, void **context)
{
    LONG *state = (LONG *)o; for (;;) { LONG was = InterlockedCompareExchange(state, 1, 0); if (was == 2) return TRUE; if (was == 0) break; Sleep(1); }
    if (f(o, arg, context)) { InterlockedExchange(state, 2); return TRUE; } InterlockedExchange(state, 0); return FALSE;
}
int WINAPI LCIDToLocaleName(LCID id, WCHAR *name, int size, DWORD flags)
{
    WCHAR l[16], c[16], s[34]; int n; if (!GetLocaleInfoW(id, LOCALE_SISO639LANGNAME, l, 16)) return 0; lstrcpyW(s, l); if (GetLocaleInfoW(id, LOCALE_SISO3166CTRYNAME, c, 16) && c[0]) { lstrcatW(s, L"-"); lstrcatW(s, c); }
    n = lstrlenW(s) + 1; if (!size) return n; if (n > size) { SetLastError(ERROR_INSUFFICIENT_BUFFER); return 0; } lstrcpyW(name, s); return n;
}
int WINAPI GetSystemDefaultLocaleName(WCHAR *name, int size) { return LCIDToLocaleName(GetSystemDefaultLCID(), name, size, 0); }
/* Every language that Windows knows is tried until the name fits. Only number formats ask for this, which the browser does itself. */
static LCID find(const WCHAR *name)
{
    WCHAR s[34]; int lang, sub; if (!name || !name[0]) return LOCALE_INVARIANT;
    for (lang = 1; lang < 0x90; lang++) for (sub = 1; sub < 0x20; sub++) if (LCIDToLocaleName(MAKELCID(MAKELANGID(lang, sub), SORT_DEFAULT), s, 34, 0) && !lstrcmpiW(s, name)) return MAKELCID(MAKELANGID(lang, sub), SORT_DEFAULT); return 0;
}
BOOL WINAPI IsValidLocaleName(const WCHAR *name) { return find(name) != 0; }
int WINAPI GetLocaleInfoEx(const WCHAR *name, LCTYPE type, WCHAR *data, int size) { LCID id = name ? find(name) : GetUserDefaultLCID(); if (!id) { SetLastError(ERROR_INVALID_PARAMETER); return 0; } return GetLocaleInfoW(id, type, data, size); }

/* ---- helpers that Windows XP's C runtime lacks, or that the compiler expects ---- */
wchar_t *wcstok_s(wchar_t *s, const wchar_t *sep, wchar_t **next)
{
    wchar_t *r; if (!s) s = *next; while (*s && wcschr(sep, *s)) s++; if (!*s) { *next = s; return 0; } r = s; while (*s && !wcschr(sep, *s)) s++; if (*s) *s++ = 0; *next = s; return r;
}
float floorf(float x) { float t; if (!(x > -8388608.0f && x < 8388608.0f)) return x; t = (float)(int)x; return t > x ? t - 1.0f : t; }
__asm__(".globl __alloca\n__alloca:\n push %ecx\n lea 8(%esp), %ecx\n1: cmp $0x1000, %eax\n jb 2f\n sub $0x1000, %ecx\n testl %eax, (%ecx)\n sub $0x1000, %eax\n jmp 1b\n2: sub %eax, %ecx\n testl %eax, (%ecx)\n mov %esp, %eax\n mov %ecx, %esp\n mov (%eax), %ecx\n mov 4(%eax), %eax\n push %eax\n ret\n");
unsigned long long __udivmoddi4(unsigned long long a, unsigned long long b, unsigned long long *rem)
{
    unsigned long long q = 0, r = 0; int i; for (i = 63; i >= 0; i--) { r = r << 1 | (a >> i & 1); if (r >= b) { r -= b; q |= 1ull << i; } } if (rem) *rem = r; return q;
}
unsigned long long __udivdi3(unsigned long long a, unsigned long long b)
{
    unsigned d, h, l, qh, r, ql; if (b >> 32 || !b) return __udivmoddi4(a, b, 0);
    d = (unsigned)b; h = (unsigned)(a >> 32); l = (unsigned)a; qh = h / d; r = h % d; __asm__("divl %4" : "=a"(ql), "=d"(r) : "0"(l), "1"(r), "r"(d)); return (unsigned long long)qh << 32 | ql;
}
long long __divdi3(long long a, long long b) { unsigned long long q = __udivdi3(a < 0 ? -(unsigned long long)a : a, b < 0 ? -(unsigned long long)b : b); return (a < 0) != (b < 0) ? -(long long)q : (long long)q; }
