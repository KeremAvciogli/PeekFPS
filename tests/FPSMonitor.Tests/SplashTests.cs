using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FPSMonitor.Tests;

public class SplashTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]             // PeekFPS is already running: its window comes up instead
    [InlineData(true, false, "--tray")]    // started with Windows
    [InlineData(true, false, "--selftest")]
    [InlineData(true, false, "--fpsprobe", "60")]
    [InlineData(true, false, "--quit")]
    [InlineData(true, false, "--migrate")]
    [InlineData(true, false, "--autostart", "on")]
    [InlineData(false, false, "--tray")]
    public void Only_a_normal_first_start_shows_the_splash(bool first, bool expected, params string[] args) =>
        Assert.Equal(expected, Splash.Wanted(args, first));

    /// <summary>Runs the clock at 60 frames a second until it is done; returns the real seconds and the graph's highest fill while loading.</summary>
    static (double Real, double FillWhileLoading) Play(SplashClock c, double loadedAt, double skipAt = double.MaxValue)
    {
        double fill = 0;
        while (!c.Done && c.Real < 60)
        {
            c.Advance(1 / 60.0, c.Real >= loadedAt, c.Real >= skipAt);
            if (c.Real < loadedAt && c.Real < SplashClock.MaxWait) fill = Math.Max(fill, SplashScene.Fill(c.T));
        }
        return (c.Real, fill);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.2)]
    [InlineData(2.9)]
    public void Loading_behind_the_animation_does_not_change_its_length(double loadedAt) =>
        Assert.Equal(SplashClock.End, Play(new SplashClock(), loadedAt).Real, 0.03);

    [Fact]
    public void Slow_loading_waits_near_92_percent_and_then_finishes()
    {
        var (real, fill) = Play(new SplashClock(), 7);
        Assert.InRange(fill, .92, .97);
        Assert.InRange(real, 8, 8.6); // the rest of the graph and the way out
    }

    [Fact]
    public void Loading_that_never_ends_holds_the_window_back_10_seconds_at_most()
    {
        var (real, fill) = Play(new SplashClock(), double.MaxValue);
        Assert.InRange(fill, .92, .98);
        Assert.InRange(real, 10.9, 11.6);
    }

    [Theory]
    [InlineData(0.5, 0)]
    [InlineData(2, double.MaxValue)] // also while still loading
    [InlineData(6, double.MaxValue)]
    public void Skipping_takes_a_quarter_of_a_second(double skipAt, double loadedAt) =>
        Assert.Equal(skipAt + SplashClock.SkipTime, Play(new SplashClock(), loadedAt, skipAt).Real, 0.04);

    [Fact]
    public void Without_animation_effects_the_logo_only_fades_for_600_ms()
    {
        var c = new SplashClock(still: true);
        c.Advance(.3, true, false);
        Assert.Equal(1, c.Opacity, 0.05);
        Assert.Equal(.6, Play(c, 0).Real, 0.03);
        Assert.Equal(0, c.Opacity, 0.01);
    }

    [Theory]
    [InlineData(false, double.MaxValue)]
    [InlineData(false, 1)] // skipped
    [InlineData(true, double.MaxValue)]
    [InlineData(true, .1)]
    public void The_settings_window_starts_to_open_a_fifth_of_a_second_before_the_end(bool still, double skipAt)
    {
        var c = new SplashClock(still);
        double ending = double.NaN;
        while (!c.Done && c.Real < 60)
        {
            c.Advance(.01, true, c.Real >= skipAt);
            if (c.Ending && double.IsNaN(ending)) ending = c.Real;
        }
        Assert.Equal(SplashClock.Overlap, c.Real - ending, 0.025);
    }

    [Fact]
    public void One_long_frame_is_the_same_as_many_short_ones()
    {
        SplashClock one = new(), many = new();
        one.Advance(5, false, false);
        for (int i = 0; i < 500; i++) many.Advance(.01, false, false);
        Assert.Equal(many.T, one.T, 1e-6);
    }
}

/// <summary>Draws moments of the animation into screenshots\splash_*.png (200 %) and checks what must be there.</summary>
[Collection("UI")]
public class SplashPictureTests
{
    const int Scale = 2;

    /// <summary>Saves the moment as it looks and returns its pixels without particles and grain (they could cover a checked part).</summary>
    static byte[] Picture(string name, double t, bool logoOnly = false) => Ui.Run(() =>
    {
        double exit = Math.Clamp((t - SplashClock.ExitStart) / (SplashClock.End - SplashClock.ExitStart), 0, 1);
        int w = (int)SplashScene.Width * Scale, h = (int)SplashScene.Height * Scale;
        var scene = new SplashScene(Scale, seed: 7);
        RenderTargetBitmap Render(double ambient)
        {
            scene.Update(t, ambient, exit, logoOnly);
            var bmp = new RenderTargetBitmap(w, h, 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
            bmp.Render(scene);
            return bmp;
        }
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(Render(t)));
        var dir = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "screenshots")).FullName;
        using (var f = File.Create(Path.Combine(dir, $"splash_{name}.png"))) png.Save(f);
        var px = new byte[w * h * 4];
        Render(0).CopyPixels(px, w * 4, 0);
        return px;
    });

    /// <summary>The brightest green value in a part of the picture (units of the 640x400 scene).</summary>
    static int Brightest(byte[] px, int x, int y, int w, int h)
    {
        int max = 0;
        for (int j = y * Scale; j < (y + h) * Scale; j++)
            for (int i = x * Scale; i < (x + w) * Scale; i++) max = Math.Max(max, px[(j * (int)SplashScene.Width * Scale + i) * 4 + 1]);
        return max;
    }

    [Theory]
    //               Peek   FPS    graph's start, graph's end
    [InlineData("0.5", false, false, false, false)]
    [InlineData("0.9", true, false, false, false)]
    [InlineData("1.2", true, false, false, false)]
    [InlineData("1.5", true, true, false, false)]
    [InlineData("1.8", true, true, true, false)]
    [InlineData("2.5", true, true, true, false)]
    [InlineData("3.8", true, true, true, true)]
    [InlineData("4.0", true, true, true, true)]
    [InlineData("4.3", false, false, false, false)]
    [InlineData("4.6", false, false, false, false)]
    public void Parts_appear_in_order(string time, bool peek, bool fps, bool graphStart, bool graphEnd)
    {
        var px = Picture(time, double.Parse(time, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(peek, Brightest(px, 200, 125, 14, 70) > 200);    // the P's stem
        Assert.Equal(fps, Brightest(px, 425, 215, 40, 28) > 100);
        Assert.Equal(graphStart, Brightest(px, 92, 330, 110, 30) > 60);
        Assert.Equal(graphEnd, Brightest(px, 500, 270, 45, 25) > 180);
        Assert.Equal(0, px[3]);                                        // rounded: the corner is see-through
        Assert.Equal(255, px[(200 * Scale * 640 * Scale + 5) * 4 + 3]); // the edge is not
    }

    [Fact]
    public void The_graph_ends_going_up()
    {
        var px = Picture("graph_end", 4.0);
        Assert.True(Brightest(px, 546, 266, 6, 8) > 180); // the line's end...
        Assert.True(Brightest(px, 100, 258, 440, 14) < 120); // ...and nothing before it as high
    }

    [Fact]
    public void Light_and_letters_have_no_cut_edges()
    {
        var beam = Picture("beam", 0.5);
        Assert.True(Brightest(beam, 184, 66, 1, 1) > 30); // no dark slit in the beam's end
        var bloom = Picture("bloom", 1.5);
        Assert.True(Brightest(bloom, 195, 120, 1, 1) - Brightest(bloom, 192, 120, 1, 1) <= 3); // no box around the word
        var word = Picture("word", 2.5);
        Assert.True(Brightest(word, 404, 145, 1, 3) > 200); // the k's foot is whole
    }

    [Fact]
    public void The_counter_waits_for_the_graph_and_stays_clear_of_the_ring()
    {
        Assert.True(Brightest(Picture("before_graph", 1.52), 82, 328, 14, 16) < 15);
        var px = Picture("ring", 3.8);
        Assert.True(Brightest(px, 540, 236, 22, 6) > 100); // the counter...
        Assert.True(Brightest(px, 540, 246, 22, 4) < 20);  // ...a gap, and the ring below it
        Assert.True(Brightest(px, 540, 252, 22, 4) > 60);
    }

    [Fact]
    public void Still_logo_has_no_graph()
    {
        var px = Picture("still", 3.7, logoOnly: true);
        Assert.True(Brightest(px, 200, 125, 14, 70) > 200);
        Assert.True(Brightest(px, 425, 215, 40, 28) > 100);
        Assert.True(Brightest(px, 90, 260, 460, 105) < 60);
    }
}
