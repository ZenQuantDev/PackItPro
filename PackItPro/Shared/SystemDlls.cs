// PackItPro/Shared/SystemDlls.cs, compiled into both programs
using System.Runtime.InteropServices;

// Windows functions come only from System32: a planted msi.dll in Downloads, next to the program, is never loaded.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
