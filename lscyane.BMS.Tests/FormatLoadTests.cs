using System.Globalization;
using System.Text;

namespace lscyane.BMS.Tests;

public class FormatLoadTests
{
    private const string Chart = "#TITLE 日本語の曲\n#ARTIST 作者\n#WAV01 sound.wav\n#00111:0100\n#UNKNOWN value\n";

    [Theory]
    [InlineData("shift_jis", false)]
    [InlineData("utf-8", true)]
    public void InputFormsMatchPathWithAutomaticDetection(string encodingName, bool includeBom)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = Encoding.GetEncoding(encodingName);
        var bytes = (includeBom ? encoding.GetPreamble() : Array.Empty<byte>())
            .Concat(encoding.GetBytes(Chart)).ToArray();
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, bytes);
            var expected = Format.Load(path);
            AssertChart(expected);
            AssertEquivalent(expected, Format.Load(bytes));
            AssertEquivalent(expected, Format.Load(new MemoryStream(bytes)));
            AssertEquivalent(expected, Format.Load(new TrackingStream(bytes, canSeek: false)));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ExplicitEncodingAndBomMatchPath()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = Encoding.GetEncoding("shift_jis");
        var bytes = encoding.GetBytes(Chart);
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, bytes);
            var expected = Format.Load(path, encoding);
            AssertChart(expected);
            AssertEquivalent(expected, Format.Load(bytes, encoding));
            AssertEquivalent(expected, Format.Load(new TrackingStream(bytes, canSeek: false), encoding));

            var utf8 = new UTF8Encoding(true);
            var bomBytes = utf8.GetPreamble().Concat(utf8.GetBytes(Chart)).ToArray();
            File.WriteAllBytes(path, bomBytes);
            var bomExpected = Format.Load(path, encoding);
            AssertChart(bomExpected);
            AssertEquivalent(bomExpected, Format.Load(bomBytes, encoding));
            AssertEquivalent(bomExpected, Format.Load(new MemoryStream(bomBytes), encoding));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeekableStreamIsRewoundAndClosed(bool detectEncoding)
    {
        var stream = new TrackingStream(Encoding.UTF8.GetBytes(Chart), canSeek: true);
        stream.Position = 5;
        var result = Format.Load(stream, detectEncoding ? null : Encoding.UTF8);
        AssertChart(result);
        Assert.True(stream.Disposed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NonSeekableStreamStartsAtCurrentPositionAndIsClosed(bool detectEncoding)
    {
        var prefix = Encoding.UTF8.GetBytes("#TITLE ignored\n");
        var stream = new TrackingStream(prefix.Concat(Encoding.UTF8.GetBytes(Chart)).ToArray(), canSeek: false, initialPosition: prefix.Length);
        var result = Format.Load(stream, detectEncoding ? null : Encoding.UTF8);
        AssertChart(result);
        Assert.True(stream.Disposed);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StreamIsClosedWhenParsingOrReadingFails(bool detectEncoding)
    {
        var encoding = detectEncoding ? null : Encoding.UTF8;
        var invalid = new TrackingStream(Encoding.UTF8.GetBytes("#RANDOM 2\n"), canSeek: false);
        Assert.Throws<NotSupportedException>(() => Format.Load(invalid, encoding));
        Assert.True(invalid.Disposed);

        var unreadable = new TrackingStream(Array.Empty<byte>(), canSeek: false, failRead: true);
        Assert.Throws<IOException>(() => Format.Load(unreadable, encoding));
        Assert.True(unreadable.Disposed);
    }

    [Fact]
    public void NullInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => Format.Load((Stream)null!));
        Assert.Throws<ArgumentNullException>(() => Format.Load((byte[])null!));
    }

    [Fact]
    public void EmptyInputIsAccepted()
    {
        Assert.Empty(Format.Load(Array.Empty<byte>()).Notes);
        var stream = new TrackingStream(Array.Empty<byte>(), canSeek: false);
        Assert.Empty(Format.Load(stream).Notes);
        Assert.True(stream.Disposed);
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    public void NumericValuesAreCultureIndependentAndRoundTrip(string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            const string text = "#BPM 120.5\n#PLAYLEVEL 12\n#RANK 3\n#PLAYER 2\n#TOTAL 100\n#LNMODE 1\n"
                + "#BPM01 1.25e2\n#STOP01 2.5\n#SCROLL01 -1.5\n#00102:0.75\n#00111:0100\n";
            var chart = Format.Load(Encoding.UTF8.GetBytes(text), Encoding.UTF8);
            AssertNumericValues(chart);

            var path = Path.GetTempFileName();
            try
            {
                chart.Save(path, Array.Empty<string>(), new OutputOption { Encoding = Encoding.UTF8 });
                var saved = File.ReadAllText(path, Encoding.UTF8);
                Assert.Contains("#BPM:120.5", saved);
                Assert.Contains("#BPM01:125", saved);
                Assert.Contains("#STOP01:2.5", saved);
                Assert.Contains("#SCROLL01:-1.5", saved);
                Assert.Contains("#00102:0.75", saved);
                AssertNumericValues(Format.Load(path, Encoding.UTF8));
            }
            finally
            {
                File.Delete(path);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Fact]
    public void IntegerValuesUseInvariantSigns()
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            var culture = (CultureInfo)CultureInfo.GetCultureInfo("fr-FR").Clone();
            culture.NumberFormat.NegativeSign = "~";
            culture.NumberFormat.PositiveSign = "!";
            CultureInfo.CurrentCulture = culture;
            var chart = Format.Load(Encoding.UTF8.GetBytes(
                "#PLAYLEVEL -12\n#RANK +3\n#PLAYER -2\n#TOTAL +100\n#LNMODE -1\n"), Encoding.UTF8);
            Assert.Equal(-12, chart.Header.PLAYLEVEL);
            Assert.Equal(3, chart.Header.RANK);
            Assert.Equal(-2, chart.Header.PLAYER);
            Assert.Equal(100, chart.Header.TOTAL);
            Assert.Equal(-1, chart.Header.LNMODE);

            var path = Path.GetTempFileName();
            try
            {
                chart.Save(path, Array.Empty<string>(), new OutputOption { Encoding = Encoding.UTF8 });
                Assert.Contains("#PLAYLEVEL:-12", File.ReadAllText(path, Encoding.UTF8));
                var reloaded = Format.Load(path, Encoding.UTF8);
                Assert.Equal(-12, reloaded.Header.PLAYLEVEL);
                Assert.Equal(-2, reloaded.Header.PLAYER);
                Assert.Equal(-1, reloaded.Header.LNMODE);
            }
            finally
            {
                File.Delete(path);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    public void InvalidNumericValuesKeepExistingErrorBehavior(string cultureName)
    {
        var previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            var chart = Format.Load(Encoding.UTF8.GetBytes("#BPM invalid\n#BPM01 invalid\n"), Encoding.UTF8);
            Assert.Equal(0m, chart.Header.BPM);
            Assert.Empty(chart.BPMDefs);
            Assert.Contains("#BPM01 invalid", chart.FreeText);
            Assert.Throws<FormatException>(() =>
                Format.Load(Encoding.UTF8.GetBytes("#00102:invalid\n"), Encoding.UTF8));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }
    }

    private static void AssertNumericValues(Format chart)
    {
        Assert.Equal(120.5m, chart.Header.BPM);
        Assert.Equal(12, chart.Header.PLAYLEVEL);
        Assert.Equal(3, chart.Header.RANK);
        Assert.Equal(2, chart.Header.PLAYER);
        Assert.Equal(100, chart.Header.TOTAL);
        Assert.Equal(1, chart.Header.LNMODE);
        Assert.Equal(125d, chart.BPMDefs["01"]);
        Assert.Equal(2.5d, chart.STOP["01"]);
        Assert.Equal(-1.5d, chart.SCROLL["01"]);
        Assert.Equal(0.75d, chart.BarMagnification[1]);
        Assert.Equal(1, Assert.Single(chart.Notes).Measure);
    }

    private static void AssertChart(Format chart)
    {
        Assert.Equal("日本語の曲", chart.Header.TITLE);
        Assert.Equal("作者", chart.Header.ARTIST);
        Assert.Equal("sound.wav", chart.WAV["01"].Data);
        var note = Assert.Single(chart.Notes);
        Assert.Equal("11", note.Channel);
        Assert.Equal(1, note.Measure);
        Assert.Equal("01", note.Value);
        Assert.Equal(0, note.Numerator);
        Assert.Equal(2, note.Denominator);
        Assert.Equal("#UNKNOWN value" + Environment.NewLine, chart.FreeText);
    }

    private static void AssertEquivalent(Format expected, Format actual)
    {
        Assert.Equal(expected.Header.TITLE, actual.Header.TITLE);
        Assert.Equal(expected.Header.ARTIST, actual.Header.ARTIST);
        Assert.Equal(expected.WAV["01"].Data, actual.WAV["01"].Data);
        Assert.Equal(expected.FreeText, actual.FreeText);
        var expectedNote = Assert.Single(expected.Notes);
        var actualNote = Assert.Single(actual.Notes);
        Assert.Equal((expectedNote.Measure, expectedNote.Channel, expectedNote.Value, expectedNote.Numerator, expectedNote.Denominator),
                     (actualNote.Measure, actualNote.Channel, actualNote.Value, actualNote.Numerator, actualNote.Denominator));
    }

    private sealed class TrackingStream : Stream
    {
        private readonly MemoryStream inner;
        private readonly bool canSeek;
        private readonly bool failRead;
        public bool Disposed { get; private set; }

        public TrackingStream(byte[] bytes, bool canSeek, int initialPosition = 0, bool failRead = false)
        {
            inner = new MemoryStream(bytes);
            inner.Position = initialPosition;
            this.canSeek = canSeek;
            this.failRead = failRead;
        }

        public override bool CanRead => inner.CanRead;
        public override bool CanSeek => canSeek && inner.CanSeek;
        public override bool CanWrite => false;
        public override long Length => canSeek ? inner.Length : throw new NotSupportedException();
        public override long Position
        {
            get => canSeek ? inner.Position : throw new NotSupportedException();
            set { if (!canSeek) throw new NotSupportedException(); inner.Position = value; }
        }
        public override int Read(byte[] buffer, int offset, int count) =>
            failRead ? throw new IOException("Read failed") : inner.Read(buffer, offset, count);
        public override long Seek(long offset, SeekOrigin origin) =>
            canSeek ? inner.Seek(offset, origin) : throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            if (disposing) inner.Dispose();
            base.Dispose(disposing);
        }
    }
}
