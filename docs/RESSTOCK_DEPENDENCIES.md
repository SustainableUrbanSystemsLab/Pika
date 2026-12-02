# ResStock dependency notices

The ResStock C# importer uses the following pinned NuGet dependencies. Preserve applicable package licenses/notices in redistributions; source package metadata is retained by the SDK-free restore script.

| Package | Version | License |
|---|---|---|
| Parquet.Net | 5.2.0 | MIT |
| IronCompress | 1.6.3 | Apache-2.0 |
| Microsoft.IO.RecyclableMemoryStream | 3.0.1 | MIT |
| Snappier | 1.1.6 | BSD-3-Clause |
| ZstdSharp.Port | 0.8.1 | MIT |

Packages and license metadata: https://www.nuget.org/packages/Parquet.Net/5.2.0 and the corresponding package/version pages.

ResStock dataset documentation and attribution: https://natlabrockies.github.io/ResStock.github.io/docs/data.html . Downloaded simulation data is cached separately and is not bundled with Pika. The tiny Parquet fixture is synthetic and is described under tests/ResStock/data/README.md.
