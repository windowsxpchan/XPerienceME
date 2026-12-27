/* Wine keeps FreeType on the far side of a Unix call. Here it is in the same file, so a call is a plain function call. */
#pragma once
#include <windows.h>
#include <winternl.h>
typedef NTSTATUS (*unixlib_entry_t)(void *);
extern const unixlib_entry_t __wine_unix_call_funcs[];
NTSTATUS call_freetype(unsigned int which, void *args);
#define __wine_init_unix_call() 0
#define WINE_UNIX_CALL(which, args) call_freetype(which, args)
