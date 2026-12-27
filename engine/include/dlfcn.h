/* Wine looks FreeType's functions up by name. They are linked in, so the lookup is a list. */
#pragma once
#define RTLD_NOW 0
void *dlsym(void *h, const char *name);
static inline void *dlopen(const char *name, int how) { return (void *)1; }
static inline int dlclose(void *h) { return 0; }
