# OemCodeAnalyzer

## Overview
OemCodeAnalyzer is a WPF desktop application for purchasing teams that turns a supplier's price list into
decisions. It reads a spreadsheet of supplier codes and OEM numbers, matches every OEM number against the
product catalogue of the Comarch ERP XL system, and shows each supplier code together with stock, open
purchase orders, the last purchase price and the demand seen on the company's B2B platform. Products that
are missing from the ERP can be created straight from the analysis, together with their OEM numbers.

![Main window - analysis of a supplier price list](docs/screenshots/main.png)

## Screenshots

| Choosing between matching products | Creating a missing product card |
|---|---|
| ![Product picker with picture preview](docs/screenshots/picker.png) | ![New product card form](docs/screenshots/create-product.png) |

| Product card clicks on the B2B platform | OEM number searches |
|---|---|
| ![B2B clicks of a product](docs/screenshots/clicks.png) | ![OEM number searches](docs/screenshots/oem-searches.png) |

*Screenshots show demo data.*

## Key Features
- **Spreadsheet import** - `.xlsx`, `.xlsm`, `.xls`, `.xlsb` and `.csv`, opened from a dialog, by drag and drop or with "Open with".
  The header row and columns are detected automatically. Rows sharing a supplier code are merged into one line.
- **OEM matching** - each supplier code is classified as *assigned* (exactly one product), *to choose* (several
  candidates) or *missing in ERP*. Candidates can be reviewed in a picker with product pictures, or picked from the ERP's own list.
- **Purchasing context per line** - stock level, quantity on active purchase orders (with document numbers in a tooltip),
  last purchase price, currency and supplier taken from purchase invoices or production receipts.
- **Demand signals** - how often each OEM number was searched for on the B2B platform, plus a breakdown of product card
  clicks by customer and search phrase.
- **Product card creation** - a validated form that creates the product in the ERP through its API, links the supplier code
  and price, and stores the OEM numbers with producers suggested from the brand names in the file.
- **Quick single-number check** - look up one OEM number without loading a file. Results stay in the order they were typed.
- **Spreadsheet-like grid** - filtering by state and free text, sorting, copying a single cell or whole rows
  (pasted into Excel as a table), and column layout remembered between sessions.
- **Export to Excel** - the full analysis with typed, formatted columns.
- **Keyboard-first workflow** - every action has a shortcut (Enter, F2-F7, Ctrl+Z, Ctrl+C...), listed in the status bar.
- **Small-screen friendly** - windows fit the monitor work area and scroll when the content does not fit.

## Project Structure
- **OemCodeAnalyzer.Core** - domain model and business logic without UI or database dependencies: the analysis
  pipeline, the OEM search index, spreadsheet parsing, product card validation and the abstractions implemented by the infrastructure.
- **OemCodeAnalyzer.Infrastructure** - SQL Server repositories, the Comarch ERP XL API client, the product picture
  provider and spreadsheet reading and writing.
- **OemCodeAnalyzer.App** - the WPF application (MVVM): views, view models, dialogs, the picture cache and the composition root.
- **OemCodeAnalyzer.Core.Tests** - xUnit tests of the core logic.

## Engineering Highlights
- **In-memory OEM index** - instead of running a `LIKE '%oem%'` query for every row, all OEM texts are loaded once into
  a few large string segments and searched with vectorized `IndexOf`. Analysing a file with thousands of rows takes seconds instead of minutes.
- **Set-based SQL** - product details, search statistics and purchase history are fetched for whole batches of products
  at once (ID lists passed as JSON and expanded with `OPENJSON`). The query plans were tuned with primary-keyed table
  variables, window functions and `OPTION (RECOMPILE)`, taking a 17,000-row analysis from about 10 minutes to about 11 seconds.
- **ERP API on a dedicated STA thread** - the native ERP API is single-threaded. All calls go through one background
  thread with its own message loop and are exposed as `async` methods, so the UI never freezes while an ERP window is open.
- **Memory-aware picture handling** - the app runs as a 32-bit process (a requirement of the ERP API). Pictures are decoded
  at a reduced size into frozen bitmaps and kept in a size-bounded LRU cache, and out-of-memory conditions are handled.
- **Clean architecture with DI** - Generic Host, constructor injection, options binding, and the core kept independent of
  WPF and SQL Server, which keeps the core logic unit-testable.

## Technology Stack
- .NET 10, WPF (Fluent theme)
- CommunityToolkit.Mvvm
- Microsoft.Extensions.Hosting (DI, configuration, options)
- Microsoft.Data.SqlClient (SQL Server)
- Comarch ERP XL API
- ClosedXML, ExcelDataReader
- Serilog
- xUnit

## License

This project is **proprietary and confidential**.

It was developed for a client and is **not permitted to be shared, redistributed, or used** without explicit written permission from the owner.

See [LICENSE](LICENSE) for details.

---

© 2026-present [calKU0](https://github.com/calKU0)
