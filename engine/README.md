# The browser engine

`build.ps1` puts together the engine that Setup installs. It takes [Supermium](https://github.com/win32ss/supermium), leaves out the files that are closed source or Microsoft's, and adds open ones in their place:

| Left out | Used instead |
|---|---|
| Supermium's 20 progwrp files | [open-progwrp](https://github.com/windowsxpchan/open-progwrp) |
| Microsoft's `DWrite.dll`, `ucrtbase.dll` and `api-ms-win-crt-*.dll` | A `DWrite.dll` built here from Wine's DirectWrite and FreeType |
| Microsoft's `dbghelp.dll` | Windows XP's own |
| Microsoft's `d3dcompiler_47.dll` | Nothing: pages are drawn without the graphics card |
| `uninstall.exe` and `.cmd` files | Not needed |

`wine\` holds unmodified files from `dlls/dwrite` in [Wine 10.0](https://www.winehq.org), except that three lines that name locks for Wine's debugger (`DebugInfo->Spare`) are removed. They are under the [LGPL 2.1 or later](licences/Wine-LGPL-2.1.txt). `glue.c`, the `.def` files and `include\` are XPerienceME's own, and stand in for what the files expect from Wine and from newer versions of Windows.
