# lscyane.BMS

[![Nuget](https://img.shields.io/nuget/vpre/lscyane.BMS.svg?style=for-the-badge)](https://www.nuget.org/packages/lscyane.BMS/)

BMSフォーマットのパーサー（.NET Standard 2.1 ライブラリ）。  
BMS系ファイルの読み込み・書き出しに対応します。

A parser library for the BMS file format targeting .NET Standard 2.1.  
Supports reading and writing BMS files.

## Features / 機能
- Headers: `#TITLE`, `#ARTIST`, `#SUBARTIST`, `#GENRE`, `#COMMENT`, `#PANEL`, `#PREVIEW`, `#PREIMAGE`, `#STAGEFILE`, `#BACKGROUND`, `#RESULTIMAGE`, `#BPM`, `#DLEVEL`, `#GLEVEL`, `#BLEVEL`, `#PLAYLEVEL`, `#RANK`, `#PLAYER`, `#TOTAL`, `#LNOBJ`
- Definitions: `#WAVxx`, `#VOLUMExx`, `#PANxx`, `#BMPxx`, `#AVIxx`, `#BPMxx`, `#STOPxx`
- Notes: general channels, BGM channel `01` sub-channel handling, bar magnification `#mmm02:<rate>`
- Free text passthrough for unknown lines

Limitations / 制限事項:
- `#RANDOM` / `#IF` / `#ENDIF` are not implemented (TODO)

## Target / 対応環境
- `netstandard2.1`
- Note: .NET Framework is not supported by .NET Standard 2.1

## Install / 導入方法
[NuGet](https://www.nuget.org/packages/lscyane.BMS/) or this repository contains a class library `lscyane.BMS`.

Example (CLI):
- `dotnet build`
- `dotnet add <your-app>.csproj reference ./lscyane.BMS/lscyane.BMS.csproj`

## Usage / 使い方

When loading, the encoding is detected automatically unless specified; Shift_JIS is used if detection fails. `CodePagesEncodingProvider` is registered internally when loading/saving.

- Read (読み込み):

```csharp
using System.Text;
using lscyane.BMS;

// Detect the encoding automatically (falling back to Shift_JIS)
var bms = Format.Load("score.bms");

// Read from a byte array or a stream, optionally specifying an encoding
var fromBytes = Format.Load(bytes, Encoding.UTF8);
var fromStream = Format.Load(stream);

// Access headers, notes, definitions
var title = bms.Header.TITLE;
int noteCount = bms.Notes.Count;
```

`Load(Stream)` closes the supplied stream on success or failure. Seekable streams
are read from the beginning; non-seekable streams are read from their current
position. Automatic encoding detection buffers the input in memory. All overloads
honor a BOM, including when an encoding is supplied. Because `Load` has multiple
overloads, a null literal must be cast to the intended input type.

Numeric values are read and written using the invariant culture (for example,
`120.5` for a fractional BPM), regardless of the device's regional settings.

- Write (書き出し):

```csharp
using System.Text;
using lscyane.BMS;

var bms = new Format();
bms.Header.TITLE = "Example";

// Write all supported headers (pass empty array to disable filtering)
// Default encoding is Shift_JIS when enc == null
bms.Save(
    path: "out.bms",
    supportedHeaders: System.Array.Empty<string>(),
    enc: Encoding.GetEncoding("Shift_JIS")
);
```

Notes / 注意:
- `supportedHeaders` に空配列を渡すとフィルタされず、サポートするヘッダがすべて出力されます。
- 読み込み時に文字コードを明示しない場合は自動判別し、判別できない場合は Shift_JIS を使用します。

## Contributing / 貢献
Issues / PR: 未定（TBD）。現時点ではバグ報告歓迎です。

## License / ライセンス
Apache License 2.0. See `LICENSE`.

Copyright (c) 2025 茶音 麦粉 (@lscyane)
