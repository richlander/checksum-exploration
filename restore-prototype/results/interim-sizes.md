
#### large: 468 packages, 626.3 MB of archives, 279.8 MB (45%) in files the restore selects

| Folder | Selected bytes | Unused bytes |
| --- | --- | --- |
| `lib/<tfm>` | 82.7 MB | 267.0 MB |
| `build` | 12.9 KB | 24.9 MB |
| `tools` | 0 B | 18.5 MB |
| `root files` | 0 B | 14.9 MB |
| `other` | 0 B | 11.7 MB |
| `runtimes/<rid>` | 184.6 MB | 4.8 MB |
| `ref/<tfm>` | 264.3 KB | 3.0 MB |
| `contentFiles` | 0 B | 807.0 KB |
| `content` | 0 B | 111.1 KB |
| `buildTransitive` | 22.5 KB | 64.3 KB |
| `buildMultiTargeting` | 554 B | 3.0 KB |
| `analyzers` | 12.3 MB | 0 B |

With `RuntimeIdentifier=linux-x64` (modeled by keeping only `runtimes/` folders for linux-x64, linux, unix and any): 130.3 MB (21%) selected.

Selected build files refer into unselected folders in 22 packages, holding 39.1 MB (an upper bound on what E, G and H could miss): microsoft.codecoverage 18.13.0 (`other build files` 12.7 MB), reportgenerator 5.6.3 (`tools`, `other build files` 9.7 MB), coverlet.collector 10.1.1 (`other build files` 7.2 MB), diffengine 20.3.1 (`tools`, `other build files` 4.7 MB), netstandard.library 2.0.3 (`other build files` 3.1 MB), xunit.runner.visualstudio 4.0.2 (`other build files` 1.4 MB), microsoft.testplatform.testhost 18.13.0 (`other build files` 201.6 KB), microsoft.net.test.sdk 18.13.0 (`other build files` 6.5 KB), opencover 4.7.1221 (`other build files` 4.8 KB), verify 32.0.1 (`other build files` 3.4 KB), microsoft.extensions.configuration.usersecrets 11.0.1 (`other build files` 2.5 KB), system.text.json 8.0.5 (`other build files` 1.8 KB), microsoft.extensions.http.resilience 11.0.0 (`other build files` 1.3 KB), microsoft.extensions.telemetry.abstractions 11.0.0 (`other build files` 1.2 KB), system.reactive 7.0.0 (`other build files` 1.2 KB), azure.core 1.65.0 (`other build files` 888 B), system.clientmodel 1.17.0 (`other build files` 692 B), magick.net-q8-anycpu 14.17.2 (`runtimes`, `other build files` 621 B), microsoft.aspnetcore.mvc.razor.runtimecompilation 11.0.1 (`other build files` 516 B), meziantou.analyzer 3.0.357 (`other build files` 500 B), azure.search.documents 12.1.0 (`other build files` 472 B), verify.xunitv3 32.0.1 (`other build files` 298 B)


Packages with the most unused bytes:

| Package | Archive | Selected | Unused | Where the unused bytes are |
| --- | --- | --- | --- | --- |
| microsoft.codecoverage 18.13.0 | 12.8 MB | 12.9 KB | 12.8 MB | `build/netstandard2.0` 12.7 MB, `files.sum` 13.1 KB, `lib/net462` 9.9 KB, `Icon.png` 1.5 KB, … (9 folders) |
| microsoft.codeanalysis.rulesettoeditorconfigconverter 4.14.0 | 10.3 MB | 0 B | 10.3 MB | `RulesetToEditorconfigConverter/Microsoft.CodeAnalysis.CSharp.dll` 2.6 MB, `RulesetToEditorconfigConverter/Microsoft.CodeAnalysis.VisualBasic.dll` 2.2 MB, `RulesetToEditorconfigConverter/Microsoft.CodeAnalysis.dll` 1.8 MB, `RulesetToEditorconfigConverter/Microsoft.CodeAnalysis.Workspaces.dll` 1.7 MB, … (31 folders) |
| reportgenerator 5.6.3 | 9.8 MB | 359 B | 9.8 MB | `tools/net47` 3.2 MB, `tools/net11.0` 1.9 MB, `tools/net9.0` 1.6 MB, `tools/net8.0` 1.6 MB, … (12 folders) |
| mimekit.core 5.1.1 | 9.2 MB | 791.9 KB | 8.4 MB | `lib/net47` 1.6 MB, `lib/net462` 1.6 MB, `lib/net48` 1.6 MB, `lib/net8.0` 1.1 MB, … (13 folders) |
| sharpcompress 0.48.1 | 9.3 MB | 1.0 MB | 8.2 MB | `lib/net6.0` 1.0 MB, `lib/net5.0` 1.0 MB, `lib/net7.0` 1.0 MB, `lib/net9.0` 1.0 MB, … (12 folders) |
| coverlet.collector 10.1.1 | 7.3 MB | 1.2 KB | 7.3 MB | `build/netstandard2.0` 2.3 MB, `build/net8.0` 1.7 MB, `build/net9.0` 1.7 MB, `build/net10.0` 1.5 MB, … (10 folders) |
| diffengine 20.3.1 | 7.2 MB | 179.3 KB | 7.0 MB | `tools/viewer` 4.7 MB, `lib/net462` 367.9 KB, `lib/net472` 364.7 KB, `lib/net48` 364.7 KB, … (15 folders) |
| microsoft.codeanalysis.csharp 5.9.0 | 12.4 MB | 5.6 MB | 6.8 MB | `lib/netstandard2.0` 6.4 MB, `lib/net10.0` 444.7 KB, `dependencies.sum` 14.5 KB, `files.sum` 5.8 KB, … (7 folders) |

Modeled fetch policies for the packages restore selects (no network; bytes and requests only):

| Policy | Requests | Bytes | Longest chain per package |
| --- | --- | --- | --- |
| Whole archives (B) | 468 | 626.3 MB | 1 |
| Tail, then the rest (D) | 855 | 616.0 MB | 2 |
| Tail, then selected files (E) | 888 | 304.4 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 728 | 319.6 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 730 | 318.0 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 715 | 355.6 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 715 | 354.4 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 609 | 353.3 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 610 | 351.8 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 607 | 355.6 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 607 | 354.4 MB | 2 |

#### medium: 97 packages, 72.7 MB of archives, 9.7 MB (13%) in files the restore selects

| Folder | Selected bytes | Unused bytes |
| --- | --- | --- |
| `tools` | 0 B | 29.9 MB |
| `lib/<tfm>` | 8.9 MB | 29.3 MB |
| `root files` | 0 B | 2.8 MB |
| `other` | 0 B | 629.3 KB |
| `build` | 2.0 KB | 110.9 KB |
| `runtimes/<rid>` | 18.6 KB | 44.3 KB |
| `ref/<tfm>` | 12.9 KB | 40.3 KB |
| `buildTransitive` | 7.1 KB | 18.4 KB |
| `analyzers` | 773.5 KB | 0 B |
| `buildMultiTargeting` | 195 B | 0 B |

With `RuntimeIdentifier=linux-x64` (modeled by keeping only `runtimes/` folders for linux-x64, linux, unix and any): 9.7 MB (13%) selected.

Selected build files refer into unselected folders in 12 packages, holding 30.0 MB (an upper bound on what E, G and H could miss): grpc.tools 2.85.0 (`native`, `tools`, `other build files` 28.7 MB), microsoft.net.illink.tasks 11.0.1 (`tools`, `other build files` 1.3 MB), microsoft.aspnetcore.app.internal.assets 11.0.1 (`other build files` 2.1 KB), microsoft.extensions.http.resilience 11.0.1 (`other build files` 1.3 KB), microsoft.extensions.telemetry.abstractions 11.0.1 (`other build files` 1.2 KB), microsoft.aspnetcore.components.analyzers 11.0.0 (`other build files` 1.0 KB), azure.core 1.63.0 (`other build files` 888 B), system.clientmodel 1.16.0 (`other build files` 692 B), yarp.reverseproxy 2.3.0 (`other build files` 460 B), aspire.azure.ai.extensions.openai 17.0.0-preview.1.26567.5 (`other build files` 247 B), aspire.rabbitmq.client 17.0.0 (`other build files` 236 B), aspire.openai 17.0.0-preview.1.26567.5 (`other build files` 227 B)


Packages with the most unused bytes:

| Package | Archive | Selected | Unused | Where the unused bytes are |
| --- | --- | --- | --- | --- |
| grpc.tools 2.85.0 | 28.7 MB | 856 B | 28.7 MB | `tools/macosx_universal` 7.7 MB, `tools/linux_x86` 5.6 MB, `tools/linux_x64` 4.9 MB, `tools/linux_arm64` 4.7 MB, … (14 folders) |
| microsoft.identity.client 4.90.0 | 3.4 MB | 415.4 KB | 3.0 MB | `lib/net472` 573.5 KB, `lib/net462` 572.9 KB, `lib/net8.0-android34.0` 570.7 KB, `lib/net8.0-ios18.0` 558.3 KB, … (10 folders) |
| openai 2.14.0 | 4.1 MB | 1.3 MB | 2.8 MB | `lib/net8.0` 1.3 MB, `lib/netstandard2.0` 1.3 MB, `lib/net10.0` 57.8 KB, `CHANGELOG.md` 26.4 KB, … (10 folders) |
| azure.core 1.63.0 | 2.2 MB | 345.3 KB | 1.9 MB | `lib/net472` 435.5 KB, `lib/net462` 435.4 KB, `lib/net8.0` 434.1 KB, `lib/netstandard2.0` 430.6 KB, … (16 folders) |
| scalar.aspnetcore 3.3.0 | 3.1 MB | 1.5 MB | 1.6 MB | `lib/net10.0` 1.6 MB, `lib/net11.0` 55.1 KB, `icon.png` 5.1 KB, `files.sum` 1.3 KB, … (7 folders) |
| microsoft.extensions.ai.abstractions 11.0.0 | 1.7 MB | 207.9 KB | 1.5 MB | `lib/net462` 295.9 KB, `lib/netstandard2.0` 294.6 KB, `lib/net8.0` 287.7 KB, `lib/net10.0` 286.7 KB, … (11 folders) |
| microsoft.net.illink.tasks 11.0.1 | 1.5 MB | 196.1 KB | 1.3 MB | `tools/netframework` 719.9 KB, `tools/net` 580.1 KB, `THIRD-PARTY-NOTICES.TXT` 18.4 KB, `build/Microsoft.NET.ILLink.targets` 5.3 KB, … (12 folders) |
| microsoft.identitymodel.tokens 8.19.2 | 1.4 MB | 133.0 KB | 1.2 MB | `lib/net472` 193.9 KB, `lib/net6.0` 193.1 KB, `lib/net8.0` 192.9 KB, `lib/net9.0` 192.5 KB, … (11 folders) |

Modeled fetch policies for the packages restore selects (no network; bytes and requests only):

| Policy | Requests | Bytes | Longest chain per package |
| --- | --- | --- | --- |
| Whole archives (B) | 97 | 72.7 MB | 1 |
| Tail, then the rest (D) | 186 | 72.7 MB | 2 |
| Tail, then selected files (E) | 191 | 15.3 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 138 | 19.1 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 138 | 19.1 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 134 | 29.9 MB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 134 | 29.9 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 108 | 28.3 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 108 | 28.3 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 108 | 29.9 MB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 108 | 29.9 MB | 2 |

#### small: 2 packages, 955.7 KB of archives, 459.4 KB (48%) in files the restore selects

| Folder | Selected bytes | Unused bytes |
| --- | --- | --- |
| `lib/<tfm>` | 418.5 KB | 441.8 KB |
| `root files` | 0 B | 53.0 KB |
| `analyzers` | 40.5 KB | 0 B |
| `build` | 444 B | 0 B |

With `RuntimeIdentifier=linux-x64` (modeled by keeping only `runtimes/` folders for linux-x64, linux, unix and any): 459.4 KB (48%) selected.

No selected build file refers into an unselected folder.


Packages with the most unused bytes:

| Package | Archive | Selected | Unused | Where the unused bytes are |
| --- | --- | --- | --- | --- |
| microsoft.openapi 3.11.0 | 775.9 KB | 327.1 KB | 448.0 KB | `lib/netstandard2.0` 375.3 KB, `lib/net8.0` 54.5 KB, `dependencies.sum` 13.7 KB, `README.md` 2.2 KB, … (6 folders) |
| microsoft.aspnetcore.openapi 11.0.1 | 179.9 KB | 132.3 KB | 46.8 KB | `dependencies.sum` 21.3 KB, `lib/net11.0` 12.0 KB, `THIRD-PARTY-NOTICES.TXT` 8.3 KB, `files.sum` 1.7 KB, … (7 folders) |

Modeled fetch policies for the packages restore selects (no network; bytes and requests only):

| Policy | Requests | Bytes | Longest chain per package |
| --- | --- | --- | --- |
| Whole archives (B) | 2 | 955.7 KB | 1 |
| Tail, then the rest (D) | 4 | 955.7 KB | 2 |
| Tail, then selected files (E) | 4 | 561.5 KB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 3 | 572.5 KB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 3 | 572.5 KB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 3 | 955.7 KB | 2 |
| Whole if ≤ 262.1 KB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 3 | 955.7 KB | 2 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 50% used, else ranges | 2 | 955.7 KB | 1 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 262.1 KB or ≥ 75% used, else ranges | 2 | 955.7 KB | 1 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 50% used, else ranges | 2 | 955.7 KB | 1 |
| Whole if ≤ 1.0 MB; else tail, then the rest if ≤ 1.0 MB or ≥ 75% used, else ranges | 2 | 955.7 KB | 1 |
