using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace lscyane.BMS
{
    /// <summary>
    /// BMS形式クラス
    /// </summary>
    public class Format
    {
        /// <summary> ヘッダ </summary>
        public Header Header { get; } = new Header();

        /// <summary> WAV定義 </summary>
        public Dictionary<string, Table> WAV { get; } = new Dictionary<string, Table>();
        /// <summary> WAV定義 - VOLUME </summary>
        public Dictionary<string, Table> VOLUME { get; } = new Dictionary<string, Table>();
        /// <summary> WAV定義 - PAN </summary>
        public Dictionary<string, Table> PAN { get; } = new Dictionary<string, Table>();
        /// <summary> BMP定義 </summary>
        public Dictionary<string, Table> BMP { get; } = new Dictionary<string, Table>();
        /// <summary> AVI定義 </summary>
        public Dictionary<string, Table> AVI { get; } = new Dictionary<string, Table>();
        /// <summary> BPM定義 </summary>
        public Dictionary<string, double> BPMDefs { get; } = new Dictionary<string, double>();
        /// <summary> STOP定義 </summary>
        public Dictionary<string, double> STOP { get; } = new Dictionary<string, double>();
        /// <summary> SCROLL定義 </summary>
        public Dictionary<string, double> SCROLL { get; } = new Dictionary<string, double>();

        /// <summary> 小節の短縮 (小節拡大率) </summary> <remarks> Key:小節番号 Value:拡大率 </remarks>
        public Dictionary<int, double> BarMagnification { get; } = new Dictionary<int, double>();

        /// <summary> ノート </summary>
        public List<Note> Notes { get; } = new List<Note>();

        /// <summary> フリーテキスト </summary>
        public string FreeText = string.Empty;

        /// <summary> 書き込み用に FreeText とは別に保持するテキスト </summary>
        public string BlindFreeText = string.Empty;


        #region テンポラリ変数
        int beforeMeasure = -1;
        int subChNum = 0;
        #endregion


        /// <summary>
        /// BMSファイルを書き出す
        /// </summary>
        /// <param name="path">保存先パス</param>
        /// <param name="supportedHeaders">出力するヘッダ</param>
        /// <param name="enc">文字コード指定</param>
        public void Save(string path, string[] supportedHeaders, OutputOption? option = null)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            option ??= new OutputOption();

            using var sw = new System.IO.StreamWriter(path, false, option.Encoding);

            // --------------------------
            // ヘッダ出力
            // --------------------------
            void WriteHeader(string key, object value)
            {
                // 値がnullのものは出力しない
                if (value == null) return;
                // サポートしていないものは出力しない
                if ((supportedHeaders.Length != 0) && (supportedHeaders.Any(x => x == key) == false)) return;
                // 出力
                var formatted = value is IFormattable formattable
                    ? formattable.ToString(null, CultureInfo.InvariantCulture)
                    : value.ToString();
                sw.WriteLine($"{key}{option.HeaderSplitter}{formatted}");
            }
            WriteHeader("#TITLE", Header.TITLE);
            WriteHeader("#ARTIST", Header.ARTIST);
            WriteHeader("#COMMENT", Header.COMMENT);
            WriteHeader("#PANEL", Header.PANEL);
            WriteHeader("#PREVIEW", Header.PREVIEW);
            WriteHeader("#PREIMAGE", Header.PREIMAGE);
            WriteHeader("#STAGEFILE", Header.STAGEFILE);
            WriteHeader("#BACKGROUND", Header.BACKGROUND);
            WriteHeader("#RESULTIMAGE", Header.RESULTIMAGE);
            WriteHeader("#BPM", Header.BPM);
            WriteHeader("#DLEVEL", Header.DLEVEL);
            WriteHeader("#GLEVEL", Header.GLEVEL);
            WriteHeader("#BLEVEL", Header.BLEVEL);
            sw.WriteLine("");
            WriteHeader("#GENRE", Header.GENRE);
            WriteHeader("#PLAYLEVEL", Header.PLAYLEVEL);
            WriteHeader("#RANK", Header.RANK);
            WriteHeader("#PLAYER", Header.PLAYER);
            WriteHeader("#TOTAL", Header.TOTAL);
            WriteHeader("#LNOBJ", Header.LNOBJ);
            if (Header.LNMODE != 0)
            {
                WriteHeader("#LNMODE", Header.LNMODE);
            }
            sw.WriteLine("");

            // --------------------------
            // 定義系出力
            // --------------------------
            var split_d = option.DefinitionSplitter;
            foreach (var kv in WAV.OrderBy(k => k.Key))
            {
                // WAV データがある時
                if (string.IsNullOrEmpty(kv.Value.Data) == false)
                {
                    var comment = string.IsNullOrEmpty(kv.Value.Comment) ? "" : $"\t;{kv.Value.Comment}";
                    sw.WriteLine($"#WAV{kv.Key}{split_d}{kv.Value.Data}{comment}");
                    // VOLUME が設定されているとき
                    if ((this.VOLUME.TryGetValue(kv.Key, out Table vol))
                     && (string.IsNullOrEmpty(vol.Data) == false)
                    ) {
                        comment = string.IsNullOrEmpty(vol.Comment) ? "" : $"\t;{vol.Comment}";
                        sw.WriteLine($"#VOLUME{kv.Key}{split_d}{vol.Data}{comment}");
                    }
                    // PAN が設定されているとき
                    if ((this.PAN.TryGetValue(kv.Key, out Table pan))
                     && (string.IsNullOrEmpty(pan.Data) == false)
                    ) {
                        comment = string.IsNullOrEmpty(pan.Comment) ? "" : $"\t;{pan.Comment}";
                        sw.WriteLine($"#PAN{kv.Key}{split_d}{pan.Data}{comment}");
                    }
                }
            }
            sw.WriteLine("");
            foreach (var kv in BMP.OrderBy(k => k.Key))
            {
                if (string.IsNullOrEmpty(kv.Value.Data) == false)
                {
                    var comment = string.IsNullOrEmpty(kv.Value.Comment) ? "" : $"\t;{kv.Value.Comment}";
                    sw.WriteLine($"#BMP{kv.Key,2}{split_d}{kv.Value.Data}");
                }
            }
            sw.WriteLine("");
            foreach (var kv in AVI.OrderBy(k => k.Key))
            {
                if (string.IsNullOrEmpty(kv.Value.Data) == false)
                {
                    var comment = string.IsNullOrEmpty(kv.Value.Comment) ? "" : $"\t;{kv.Value.Comment}";
                    sw.WriteLine($"#AVI{kv.Key,2}{split_d}{kv.Value.Data}");
                }
            }
            sw.WriteLine("");
            foreach (var kv in BPMDefs.OrderBy(k => k.Key))
            {
                if (double.IsNaN(kv.Value) == false)
                {
                    sw.WriteLine($"#BPM{kv.Key,2}{split_d}{kv.Value.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            sw.WriteLine("");
            foreach (var kv in STOP.OrderBy(k => k.Key))
            {
                if (double.IsNaN(kv.Value) == false)
                {
                    sw.WriteLine($"#STOP{kv.Key,2}{split_d}{kv.Value.ToString(CultureInfo.InvariantCulture)}");
                }
            }
            sw.WriteLine("");
            foreach (var kv in SCROLL.OrderBy(k => k.Key))
            {
                if (double.IsNaN(kv.Value) == false)
                {
                    sw.WriteLine($"#SCROLL{kv.Key,2}{split_d}{kv.Value.ToString(CultureInfo.InvariantCulture)}");
                }
            }

            sw.WriteLine("");
            foreach (var kv in this.BarMagnification.OrderBy(k => k.Key))
            {
                sw.WriteLine($"#{kv.Key:D03}02:{kv.Value.ToString(CultureInfo.InvariantCulture)}");
            }

            // --------------------------
            // ノート出力（小節・チャンネル・Denominatorごとにグループ化）
            // --------------------------
            var notesByMeasureChannelDen = this.Notes
                // 小節番号、チャンネル番号、Denominatorごとにグループ化
                .GroupBy(n => new { n.Measure, n.Channel, n.Denominator })
                // 小節番号→チャンネル番号→Denominatorの順でソート
                .OrderBy(g => g.Key.Measure)
                .ThenBy(g => g.Key.Channel)
                .ThenBy(g => g.Key.Denominator);

            int current_measure = 0;
            string last_ch = "00";
            int last_subch = -1;
            foreach (var group in notesByMeasureChannelDen)
            {
                int measure = group.Key.Measure;            // 小節番号
                var channel = group.Key.Channel;            // チャンネル番号
                if (channel.Length > 2)
                {
                    // サブチャンネル形式にしていたのを戻す
                    channel = channel.Substring(0, 2);
                }
                int denominator = group.Key.Denominator;    // 分母（小節内の分割数）

                // 小節・チャンネル・Denominatorごとのノート一覧をNumerator順に並べ替え
                var notesInGroup = group.OrderBy(n => n.Numerator).ToList();

                // 出力用の文字列を作成（'0'で初期化、各ノートが2文字ずつ使用）
                char[] data = new string('0', denominator * 2).ToCharArray();

                foreach (var note in notesInGroup)
                {
                    // Numeratorの位置に2文字分を埋め込む
                    data[note.Numerator * 2] = note.Value[0];
                    data[note.Numerator * 2 + 1] = note.Value[1];
                }

                // TODO: 小節番号毎に改行を入れるオプション
                {
                    // 小節番号変化を検知
                    if (current_measure != measure)
                    {
                        last_subch = -1;
                        current_measure = measure;
                        sw.WriteLine("");
                    }
                }

                // サブチャンネル定義だったとき
                if (group.Key.Channel.Length > 2)
                {
                    // メインチャンネルを出力していなかったら、ダミーを出力する
                    if ((last_ch != channel) || (last_subch < 0))
                    {
                        last_subch++;
                        last_ch = channel;
                        sw.WriteLine($"#{measure:000}{channel}:00");
                    }

                    // サブチャンネルダミー
                    last_subch++;
                    var current_subch = (group.Key.Channel.Length != 4) ? 0 : (int.Parse(group.Key.Channel.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                    for (; last_subch < current_subch; last_subch++)
                    {
                        sw.WriteLine($"#{measure:000}{channel}:00");
                    }
                } 
                else
                {
                    // メインチャンネル出力
                    last_ch = channel;
                    last_subch = 0;
                }

                // 出力例: #0010A:00001700...
                // 小節番号3桁＋チャンネル2桁（36進数）＋:＋データ列
                sw.WriteLine($"#{measure:000}{channel}:{new string(data)}");
            }
            sw.WriteLine("");

            // --------------------------
            // FreeText 出力
            // --------------------------
            sw.WriteLine("");
            sw.WriteLine(this.BlindFreeText);
            sw.WriteLine(this.FreeText);
            sw.WriteLine("");

            sw.Flush();
        }


        /// <summary>
        /// BMSファイルを読み込む
        /// </summary>
        /// <param name="path">ファイルパス</param>
        /// <param name="enc">文字コード。null の場合は自動判別する。</param>
        public static Format Load(string path, Encoding? enc = null)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            if (enc == null)
            {
                enc = DetectEncoding(File.ReadAllBytes(path));
            }

            using var sr = new StreamReader(path, enc);
            return LoadReader(sr);
        }

        /// <summary>
        /// ストリームからBMSを読み込む。成功・失敗にかかわらずストリームを閉じる。
        /// </summary>
        /// <param name="stream">シーク可能な場合は先頭から、それ以外は現在位置から読み込むストリーム。</param>
        /// <param name="enc">文字コード。null の場合は入力全体をメモリに読み込み、自動判別する。</param>
        public static Format Load(Stream stream, Encoding? enc = null)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            using (stream)
            {
                if (stream.CanSeek) stream.Seek(0, SeekOrigin.Begin);
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                if (enc == null)
                {
                    using var buffer = new MemoryStream();
                    stream.CopyTo(buffer);
                    enc = DetectEncoding(buffer.ToArray());
                    buffer.Position = 0;
                    using var bufferedReader = new StreamReader(buffer, enc);
                    return LoadReader(bufferedReader);
                }

                using var reader = new StreamReader(stream, enc, true, 1024, leaveOpen: true);
                return LoadReader(reader);
            }
        }

        /// <summary>
        /// バイト列からBMSを読み込む。
        /// </summary>
        /// <param name="bytes">BMSのバイト列。</param>
        /// <param name="enc">文字コード。null の場合は自動判別する。</param>
        public static Format Load(byte[] bytes, Encoding? enc = null)
        {
            if (bytes == null) throw new ArgumentNullException(nameof(bytes));

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            enc ??= DetectEncoding(bytes);
            using var reader = new StreamReader(new MemoryStream(bytes, writable: false), enc);
            return LoadReader(reader);
        }

        static Encoding DetectEncoding(byte[] bytes)
        {
            var charSet = Hnx8.ReadJEnc.ReadJEnc.JP.GetEncoding(bytes, bytes.Length, out string text);
            return charSet?.GetEncoding() ?? Encoding.GetEncoding("Shift_JIS");
        }

        static Format LoadReader(StreamReader sr)
        {
            var bms = new Format();
            while (!sr.EndOfStream)
            {
                var line = sr.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(line) || !line.StartsWith("#"))
                    continue;

                // ヘッダ系の判定
                if (ParseHeader(bms, line))
                    continue;

                // 定義系の判定
                if (ParseDefinition(bms, line))
                    continue;

                // ノート系の判定
                if (ParseNotes(bms, line))
                    continue;

                // ここまで来たら不明な行
                System.Diagnostics.Debug.WriteLine("[Warning] 不明な行をFreeテキストとして処理します");
                System.Diagnostics.Debug.WriteLine("       -> " + line);
                bms.FreeText += line + Environment.NewLine;
            }

            return bms;
        }


        /// <summary>
        ///  ヘッダ系の判定
        /// </summary>
        /// <returns>true:ヘッダ  false:ヘッダではなかった</returns>
        static bool ParseHeader(Format bms, string line)
        {
            var match = Regex.Match(line, @"^(#[A-Za-z0-9_]+)\s*[:\s]?(.*)$");
            if (match.Success)
            {
                string key = match.Groups[1].Value.ToUpperInvariant();
                string value = match.Groups[2].Value.Trim();

                // ヘッダ情報を設定
                switch (key.ToUpper())
                {
                    case "#TITLE":      bms.Header.TITLE = value; break;
                    case "#ARTIST":     bms.Header.ARTIST = value; break;
                    case "#SUBARTIST":  bms.Header.SUBARTIST = value; break;
                    case "#GENRE":      bms.Header.GENRE = value; break;
                    case "#COMMENT":    bms.Header.COMMENT = value; break;
                    case "#PANEL":      bms.Header.PANEL = value; break;
                    case "#PREVIEW":    bms.Header.PREVIEW = value; break;
                    case "#PREIMAGE":   bms.Header.PREIMAGE = value; break;
                    case "#STAGEFILE":  bms.Header.STAGEFILE = value; break;
                    case "#BACKGROUND": bms.Header.BACKGROUND = value; break;
                    case "#RESULTIMAGE":bms.Header.RESULTIMAGE = value; break;
                    case "#BPM":        bms.Header.BPM = decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var bpm) ? bpm : 0; break;
                    case "#DLEVEL":     bms.Header.DLEVEL = value; break;
                    case "#GLEVEL":     bms.Header.GLEVEL = value; break;
                    case "#BLEVEL":     bms.Header.BLEVEL = value; break;
                    case "#PLAYLEVEL":  bms.Header.PLAYLEVEL = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var plv) ? plv : 0; break;
                    case "#RANK":       bms.Header.RANK = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rnk) ? rnk : 0; break;
                    case "#PLAYER":     bms.Header.PLAYER = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var ply) ? ply : 0; break;
                    case "#TOTAL":      bms.Header.TOTAL = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var tot) ? tot : 0; break;
                    case "#LNOBJ":      bms.Header.LNOBJ = value; break;
                    case "#LNMODE":     bms.Header.LNMODE = int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var lnmode) ? lnmode : 0; break;

                    case "#RANDOM": throw new NotSupportedException("Not Supported #RANDOM");
                    case "#IF": throw new NotSupportedException("Not Supported #IF");
                    case "#ENDIF": throw new NotSupportedException("Not Supported #ENDIF");

                    // 対応予定なし
                    case "#BGMWAV":
                        // 古くからのBMSプレイヤーは全て対応しているが、最近の「キー音必須」文化ではほぼ使われない。
                        // キー音文化が根付く前のBMSに多用されたが、今は非推奨気味
                        // 曲開始時に自動再生・常にループ・停止は不可
                        System.Diagnostics.Debug.WriteLine($"非対応のBMSヘッダ : {key} - {value}");
                        break;
                    default: return false;   // 処理可能なヘッダではない
                }
                return true;
            }
            return false;
        }


        /// <summary>
        /// 定義系の判定
        /// </summary>
        /// <returns>true:定義系  false:定義系ではなかった</returns>
        static bool ParseDefinition(Format bms, string line)
        {
            // 定義系 (#WAV01 xxx.wav) の抽出
            line = line.Replace(':', ' ');                  // 分割記号を空白に統一
            if (!line.Contains(" ")) return false;          // 分割記号(空白)がない場合は定義系ではない
            var parts = line.Replace('\t',' ').Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);    // 空白で分割
            if (parts.Length < 2) return false;             // 分割出来ていなければ定義系ではない
            var key = parts[0].Trim();                      // 定義名
            var value = parts[1].Trim();                    // 値

            if (key.StartsWith("#WAV"))
            {
                var idStr = key.Substring(4, 2); // "01" 部分
                bms.WAV[idStr] = new Table(value);
                return true;
            }
            else if (key.StartsWith("#VOLUME"))
            {
                var idStr = key.Substring(7, 2); // "01" 部分
                bms.VOLUME[idStr] = new Table(value);
                return true;
            }
            else if (key.StartsWith("#PAN"))
            {
                var idStr = key.Substring(4, 2); // "01" 部分
                bms.PAN[idStr] = new Table(value);
                return true;
            }
            else if (key.StartsWith("#BMP"))
            {
                var idStr = key.Substring(4, 2); // "01" 部分
                bms.BMP[idStr] = new Table(value);
                return true;
            }
            else if (key.StartsWith("#AVI"))
            {
                var idStr = key.Substring(4, 2); // "01" 部分
                bms.AVI[idStr] = new Table(value);
                return true;
            }
            else if (key.StartsWith("#BPM"))
            {
                var idStr = key.Substring(4, 2); // "01" 部分
                if (!double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var bpmValue))
                    return false;
                bms.BPMDefs[idStr] = bpmValue;
                return true;
            }
            else if (key.StartsWith("#STOP"))
            {
                var idStr = key.Substring(5, 2); // "01" 部分
                if (!double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var stpValue))
                    return false;
                bms.STOP[idStr] = stpValue;
                return true;
            }
            else if (key.StartsWith("#SCROLL"))
            {
                var idStr = key.Substring(7, 2); // "01" 部分
                if (!double.TryParse(value, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var scrollValue))
                    return false;
                bms.SCROLL[idStr] = scrollValue;
                return true;
            }
            return false; // 処理可能な定義ではない
        }


        /// <summary>
        /// ノート系の判定
        /// </summary>
        /// <returns>true:ノート系  false:ノート系ではなかった</returns>
        static bool ParseNotes(Format bms, string line)
        {
            if (line.Length < 7)
            {
                return false;   // ↓のSubstring処理の例外対策。この文字数の時点でノート系ではないので除外
            }

            // ノート系 (#<小節番号><チャンネル>:<データ列>)
            var header = line.Substring(1, 5); // "00111" 部分
            if (!int.TryParse(header.Substring(0, 3), NumberStyles.Integer, CultureInfo.InvariantCulture, out var measure)) return false;

            // エラーチェック : チャンネル番号の確認
            var channel = header.Substring(3, 2);
            if (channel.Length != 2)
            {
                System.Diagnostics.Debug.WriteLine("[Warning] チャンネル番号の長さが2ではない");
                System.Diagnostics.Debug.WriteLine("       -> " + channel);
                return false;
            }

            var data = line[(1 + 5 + 1)..].Trim();  // ":"以降

            // 特殊チャンネル [小節の短縮]
            if (channel == "02")
            {
                double mag = double.Parse(data, CultureInfo.InvariantCulture);
                bms.BarMagnification.Add(measure, mag);
                return true;
            }
         
            // エラーチェック : 通常チャンネルのデータ部確認
            if (data.Length % 2 != 0)               // 2桁ごとに区切られる
            {
                System.Diagnostics.Debug.WriteLine("[Warning] ノート定義データ部が偶数桁になっていない");
                System.Diagnostics.Debug.WriteLine("       -> " + data);
                return false;
            }

            // BGMチャンネルの時、サブ(重複)チャンネル処理
            if (channel == "01")
            {
                if (bms.beforeMeasure != measure)
                {
                    bms.beforeMeasure = measure;
                    bms.subChNum = 0;
                }
                else
                {
                    bms.subChNum++;
                }
            }

            var denominator = data.Length / 2;
            for (int i = 0; i < denominator; i++)
            {
                var value = data.Substring(i * 2, 2);

                // 00のデータは無視
                if (value == "00") continue;

                bms.Notes.Add(new Note
                {
                    // BGMチャンネルが複数あった場合は、サブチャンネルとして追加する
                    Channel = channel + ((channel == "01") && (bms.subChNum != 0) ? bms.subChNum.ToString("X02") : string.Empty),
                    Measure = measure,
                    Value = value,
                    Numerator = i,
                    Denominator = denominator
                });
            }

            return true;
        }
    }
}
