# lib

Libraries that are not available on NuGet.

| File | Source | Used by |
|---|---|---|
| `cdn_api20251.net.dll` | Comarch ERP XL 2025.1 (.NET wrapper over the XL API, x86) | `OemCodeAnalyzer.Infrastructure` |

The DLL is proprietary and is **not** part of this repository - it comes with a Comarch ERP XL installation.
The native `cdn_api.dll` and `cdn_sys.dll` are loaded at run time from the XL installation folder.
