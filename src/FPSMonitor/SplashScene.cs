using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace FPSMonitor;

/// <summary>
/// The opening animation's picture, 640x400. Built once; <see cref="Update"/> then only moves, fades and masks the parts,
/// all from the same time. Numbers are the approved design's: CSS pixels, seconds, and blur given as its sigma.
/// </summary>
public sealed class SplashScene : ContainerVisual
{
    public const double Width = 640, Height = 400;
    const int ParticleCount = 38, GrainSize = 96;
    const double WordSize = 100, WordHeight = 104, WordSpacing = -3.5, FpsSize = 30, FpsSpacing = 6, CounterSize = 13;
    const double GraphWidth = 460, GraphBase = 94, LineWidth = 2.4, LineWidthLit = 3.8, LineGlow = 3.2;

    static readonly Color Amber = Color.FromRgb(0xF5, 0xA6, 0x23);

    static double Seg(double t, double a, double b) => Math.Clamp((t - a) / (b - a), 0, 1);
    static double EaseOut(double t) => 1 - Math.Pow(1 - t, 4);
    static double EaseInOut(double t) => t < .5 ? 4 * t * t * t : 1 - Math.Pow(-2 * t + 2, 3) / 2;
    static double EaseSine(double t) => -(Math.Cos(Math.PI * t) - 1) / 2;
    static double Back(double t) => 1 + 2.3 * Math.Pow(t - 1, 3) + 1.3 * Math.Pow(t - 1, 2);
    static double Bell(double t, double a, double b) => Math.Sin(Seg(t, a, b) * Math.PI);

    /// <summary>How full the graph is (0-1) at a time of the animation.</summary>
    public static double Fill(double t) => EaseSine(Seg(t, 1.55, 3.7));

    record Particle(DrawingVisual Visual, double X, double Y, double Speed, double Alpha, double Phase);

    readonly double scale;
    readonly Random random;
    readonly Typeface wordFace = Face("Segoe UI Variable Display", "Segoe UI"), monoFace = Face("Cascadia Mono", "Consolas");
    readonly Dictionary<(char, double), Geometry> glyphs = [];

    readonly List<Particle> particles = [];
    readonly ContainerVisual dust = new(), camera = new(), word = new(), fringe = new(), beam = new(), fps = new(), graph = new();
    readonly DrawingVisual grain = new(), glow = new(), bloom = new(), letters = new(), fpsText = new(), fpsNear = new(), fpsWide = new(),
        area = new(), lineGlow = new(), ring = new(), dot = new(), counter = new();
    readonly MatrixTransform cameraMove = new();
    readonly ScaleTransform glowScale = new(1, 1, 320, 160);
    readonly BlurEffect cameraBlur = new(), fpsBlur = new(), nearBlur = new(), wideBlur = new();
    readonly LinearGradientBrush reveal = Horizontal((Colors.Black, 0), (Color.FromArgb(0, 0, 0, 0), 1));
    readonly List<LinearGradientBrush> bands = []; // of the colour fringe
    readonly LinearGradientBrush shine = Horizontal(
        (Color.FromArgb(0, 255, 246, 226), .44), (Color.FromArgb(230, 255, 246, 226), .5), (Color.FromArgb(0, 255, 246, 226), .56));
    readonly RectangleGeometry graphClip = new();
    readonly LinearGradientBrush glowEnd = Horizontal((Colors.Black, 0), (Color.FromArgb(0, 0, 0, 0), 1));
    readonly Pen line, ringPen = new(Solid(Color.FromRgb(0xFF, 0xD9, 0x8A)), 1.5);
    readonly EllipseGeometry ringShape = new(new Point(), 4, 4);
    readonly PathGeometry path;
    readonly double wordWidth, fpsAdvance, counterAdvance, counterBaseline;
    int fpsStep = -1;
    string counterShown = "";

    /// <param name="scale">Device pixels per unit, for the grain (one grain = one pixel).</param>
    /// <param name="seed">Fixed by tests so that pictures repeat.</param>
    public SplashScene(double scale, int? seed = null)
    {
        this.scale = scale;
        random = seed is { } n ? new Random(n) : new Random();
        Clip = Frozen(new RectangleGeometry(new Rect(0, 0, Width, Height), 12, 12));

        var all = new Rect(0, 0, Width, Height);
        double corner = Math.Sqrt(2); // CSS sizes an ellipse to the farthest corner: this times the distance to the farthest sides
        var back = new DrawingVisual();
        Draw(back, dc => dc.DrawRectangle(Solid(Color.FromRgb(6, 7, 10)), null, all));
        for (int i = 0; i < ParticleCount; i++) AddParticle();
        BuildGrain();
        var vignette = new DrawingVisual();
        Draw(vignette, dc =>
        {
            dc.DrawRectangle(Radial(new Point(320, 200), 320 * corner, 200 * corner, (Color.FromArgb(0, 0, 0, 0), .55), (Color.FromArgb(166, 0, 0, 0), 1)), null, all);
            dc.DrawRectangle(Radial(new Point(320, 168), 320 * corner, 232 * corner, (Color.FromArgb(128, 40, 30, 14), 0), (Color.FromArgb(0, 40, 30, 14), .55)), null, all);
        });
        Draw(glow, dc => dc.DrawRectangle(Radial(new Point(320, 160), 300 * corner, 170 * corner, (Alpha(Amber, .17), 0), (Alpha(Amber, 0), .62)),
            null, new Rect(20, -10, 600, 340)));
        glow.Transform = glowScale;

        fpsAdvance = Text("0", monoFace, FpsSize).WidthIncludingTrailingWhitespace + FpsSpacing;
        var zero = Text("0", monoFace, CounterSize);
        counterAdvance = zero.WidthIncludingTrailingWhitespace;
        counterBaseline = zero.Baseline;
        wordWidth = BuildWord();
        word.Offset = new Vector(320 - .6 * wordWidth, 156 - WordHeight / 2);
        path = BuildGraph(out line);
        graph.Offset = new Vector(90, 268);

        camera.Transform = cameraMove;
        Add(camera, glow, word, graph);
        Add(this, back, dust, grain, vignette, camera);
        Update(0, 0, 0);
    }

    /// <summary>Shows one moment.</summary>
    /// <param name="t">Time of the animation; it waits near 92 % of the graph while the app is still loading.</param>
    /// <param name="ambient">Time since the start, for the particles and the grain: they never wait.</param>
    /// <param name="exit">The way out, 0-1: the scene drifts up, blurs and fades.</param>
    /// <param name="logoOnly">Windows' animation effects are off: the word and "FPS" alone.</param>
    public void Update(double t, double ambient, double exit, bool logoOnly = false)
    {
        double finish = Bell(t, 3.7, 4.3); // everything lights up together when the graph is full

        double fade = logoOnly ? 0 : Seg(ambient, 0, 1) * (1 - exit);
        foreach (var p in particles)
        {
            double y = p.Y - p.Speed * ambient;
            y -= Math.Floor((y + .03) / 1.06) * 1.06; // leaves at the top, comes back at the bottom
            p.Visual.Offset = new Vector(p.X * Width, y * Height);
            p.Visual.Opacity = p.Alpha * (.65 + .35 * Math.Sin(ambient * 2 + p.Phase)) * fade;
        }
        grain.Opacity = logoOnly ? 0 : Seg(ambient, 0, .6) * (1 - exit);
        int shift = (int)(ambient * 20) * 7919; // the ready-made texture jumps 20 times a second
        grain.Offset = new Vector(-(shift % GrainSize) / scale, -(shift / GrainSize % GrainSize) / scale);

        double ex = EaseSine(exit), zoom = 1.05 - .05 * EaseOut(Seg(t, 0, 4)) + ex * .02;
        cameraMove.Matrix = new Matrix(zoom, 0, 0, zoom, 320 * (1 - zoom), 168 * (1 - zoom) - ex * 14 * zoom);
        camera.Opacity = 1 - ex;
        Blur(camera, cameraBlur, ex * 6);

        glow.Opacity = Math.Min(1, Seg(t, .1, 1.2) * .85 + finish * .5);
        glowScale.ScaleX = glowScale.ScaleY = .7 + .3 * EaseOut(Seg(t, .1, 1.6)) + .12 * finish;

        // The beam uncovers the word; x = where it is, in percent of the word's width.
        double x = EaseInOut(Seg(t, .3, 1.45)) * 112 - 6;
        double open = x + 5 * Math.Max(0, x - 98); // past the last letter it runs ahead, to clear the letter's end and the bloom around it
        Span(reveal, open - 8, open);
        bloom.Opacity = .45 * Bell(t, .3, 2) + .35 * finish;
        foreach (var b in bands) Span(b, x - BandBefore, x + BandAfter);
        fringe.Opacity = Bell(t, .3, 1.5);
        beam.Offset = new Vector(x / 100 * wordWidth, 0);
        beam.Opacity = Bell(t, .28, 1.55);

        // A 112 degree highlight in the middle of a strip 3.2 times as wide as the word, slid from left to right over it.
        double sweep = 120 - 140 * EaseInOut(Seg(t, 1.55, 2.55)), angle = 112 * Math.PI / 180;
        var centre = new Point(-2.2 * wordWidth * sweep / 100 + 1.6 * wordWidth, WordHeight / 2);
        var dir = new Vector(Math.Sin(angle), -Math.Cos(angle));
        var half = dir * ((3.2 * wordWidth * Math.Abs(dir.X) + WordHeight * Math.Abs(dir.Y)) / 2);
        shine.StartPoint = centre - half;
        shine.EndPoint = centre + half;

        double f = Seg(t, 1.3, 2);
        fps.Opacity = Math.Min(1, f * 2.5);
        if (f > 0)
        {
            double back = (1 - Back(Seg(t, 1.3, 1.9))) * -12, lit = .55 + .45 * finish;
            fps.Offset = new Vector(wordWidth - 10 + back, WordHeight + 4 + back);
            Blur(fps, fpsBlur, (1 - EaseOut(f)) * 3);
            ShowFps((int)(t * 22));
            Blur(fpsNear, nearBlur, 6 * lit + 2);
            Blur(fpsWide, wideBlur, 19 * lit);
            fpsNear.Opacity = .6 * lit + .1;
            fpsWide.Opacity = .35 * lit;
        }

        graph.Opacity = logoOnly ? 0 : Seg(t, 1.45, 1.9);
        double g = Fill(t);
        bool drawing = g > 0 && g < 1;
        path.GetPointAtFractionLength(g, out var tip, out _);
        // While it grows the dot covers the cut end; when full the line keeps its round cap.
        graphClip.Rect = new Rect(-4, -40, tip.X + 4 + (g < 1 ? 0 : 4), 160);
        double soft = LineGlow * Math.Sqrt(3), end = tip.X + (g < 1 ? 0 : 100); // the glow fades out around the tip, as if blurred there
        glowEnd.StartPoint = new Point(end - soft, 0);
        glowEnd.EndPoint = new Point(end + soft, 0);
        line.Thickness = LineWidth + (LineWidthLit - LineWidth) * finish;
        lineGlow.Opacity = line.Thickness / LineWidthLit;
        dot.Offset = ring.Offset = (Vector)tip;
        dot.Opacity = drawing ? 1 : 0;
        double spread = EaseOut(Seg(t, 3.7, 4.3)), radius = 4 + spread * 26;
        ringShape.RadiusX = ringShape.RadiusY = radius;
        counter.Offset = new Vector(tip.X, tip.Y - 8 - radius); // the ring pushes it up as it spreads
        counter.Opacity = Seg(t, 1.6, 1.9) - Seg(t, 3.7, 4);
        ShowCounter(((int)(g * 240 + .5)).ToString(CultureInfo.InvariantCulture));
        ring.Opacity = spread > 0 ? (1 - spread) * .85 : 0;
    }

    void Span(LinearGradientBrush b, double from, double to)
    {
        b.StartPoint = new Point(from / 100 * wordWidth, 0);
        b.EndPoint = new Point(to / 100 * wordWidth, 0);
    }

    // Characters change 22 times a second (one step); the letters settle one after another.
    void ShowFps(int step)
    {
        const string Scramble = "0123456789#%&<>/";
        int solved = (int)(Seg(step / 22.0, 1.3, 2) * 4);
        if (step == fpsStep || solved == 4 && fpsStep > 44) return;
        fpsStep = step;
        string text = string.Concat("FPS".Select((c, i) => i < solved ? c : Scramble[random.Next(Scramble.Length)]));
        Draw(fpsWide, dc => Letters(dc, text, FpsSize, fpsAdvance, Solid(Amber)));
        Draw(fpsNear, dc => Letters(dc, text, FpsSize, fpsAdvance, Solid(Amber)));
        Draw(fpsText, dc => Letters(dc, text, FpsSize, fpsAdvance, Solid(Amber)));
    }

    void ShowCounter(string text)
    {
        if (text == counterShown) return;
        counterShown = text;
        Draw(counter, dc =>
        {
            dc.PushTransform(new TranslateTransform(-text.Length * counterAdvance / 2, -counterBaseline)); // centred, on its baseline
            Letters(dc, text, CounterSize, counterAdvance, ringPen.Brush);
        });
    }

    void Letters(DrawingContext dc, string text, double size, double advance, Brush brush)
    {
        for (int i = 0; i < text.Length; i++)
        {
            if (!glyphs.TryGetValue((text[i], size), out var g))
                glyphs[(text[i], size)] = g = Frozen(Text(text[i].ToString(), monoFace, size).BuildGeometry(new Point()));
            dc.PushTransform(new TranslateTransform(i * advance, 0));
            dc.DrawGeometry(brush, null, g);
            dc.Pop();
        }
    }

    void AddParticle()
    {
        double z = random.NextDouble(), r = z * z * 3 + .5; // z = nearness
        var v = new DrawingVisual();
        Draw(v, dc =>
        {
            Halo(dc, r, z * 4, Alpha(Amber, .6));
            dc.DrawEllipse(Solid(Color.FromRgb(245, 182, 90)), null, new Point(), r, r);
        });
        particles.Add(new Particle(v, random.NextDouble(), random.NextDouble(), .05 + z * .28, .1 + z * .38, random.NextDouble() * 6));
        dust.Children.Add(v);
    }

    /// <summary>A blurred disc as a radial gradient: the Gaussian with the disc's weight and spread.</summary>
    static void Halo(DrawingContext dc, double r, double sigma, Color c)
    {
        double variance = sigma * sigma + r * r / 4, size = 3 * Math.Sqrt(variance), peak = Math.Min(1, r * r / (2 * variance));
        var stops = Enumerable.Range(0, 11).Select(i => (Alpha(c, c.A / 255.0 * peak * (i == 10 ? 0 : Math.Exp(-.045 * i * i))), i / 10.0));
        dc.DrawEllipse(Radial(new Point(), size, size, [.. stops]), null, new Point(), size, size);
    }

    void BuildGrain()
    {
        var px = new byte[GrainSize * GrainSize * 4];
        random.NextBytes(px);
        for (int i = 0; i < px.Length; i += 4)
        {
            px[i + 1] = px[i + 2] = px[i];
            px[i + 3] = 12;
        }
        var tile = Frozen(BitmapSource.Create(GrainSize, GrainSize, 96, 96, PixelFormats.Bgra32, null, px, GrainSize * 4));
        double size = GrainSize / scale;
        RenderOptions.SetBitmapScalingMode(grain, BitmapScalingMode.NearestNeighbor);
        Draw(grain, dc => dc.DrawRectangle(
            Frozen(new ImageBrush(tile) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, size, size) }),
            null, new Rect(0, 0, Width + size, Height + size)));
    }

    /// <summary>"Peek" with its bloom, colour fringe, highlight and beam, and "FPS" below it. Returns the word's width.</summary>
    double BuildWord()
    {
        const string Word = "Peek";
        double Wide(string s) => Text(s, wordFace, WordSize).WidthIncludingTrailingWhitespace;
        double Start(int i) => Wide(Word[..(i + 1)]) - Wide(Word[i].ToString()) + i * WordSpacing; // after kerning with the letter before
        var text = Text(Word, wordFace, WordSize);
        double top = Math.Floor((WordHeight - text.Height) / 2 + text.Baseline) - text.Baseline; // browsers put the baseline on a whole pixel
        var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
        for (int i = 0; i < Word.Length; i++)
            shape.Children.Add(Text(Word[i].ToString(), wordFace, WordSize).BuildGeometry(new Point(Start(i), top)));
        shape.Freeze();
        double width = Wide(Word) + Word.Length * WordSpacing;

        var around = Rect.Inflate(new Rect(0, 0, width, WordHeight), 54, 54); // the whole bloom: three times its sigma
        var blurred = Baked(dc => dc.DrawGeometry(Solid(Amber), null, shape), 18, around);
        Draw(bloom, dc => dc.DrawImage(blurred, around));
        bloom.OpacityMask = reveal;

        // Red 2 px to the left and cyan 2 px to the right, "screen" blended in the design. Under the word, with the part they
        // share in the screen mix of both colours, normal blending gives the same picture.
        Geometry red = Moved(shape, -2), cyan = Moved(shape, 2);
        Fringe(red, cyan, GeometryCombineMode.Exclude, Band(width, 1, 0));
        Fringe(cyan, red, GeometryCombineMode.Exclude, Band(width, 0, 1));
        Fringe(red, cyan, GeometryCombineMode.Intersect, Band(width, 1, 1));

        var fill = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, WordHeight) };
        fill.GradientStops.Add(new GradientStop(Colors.White, 0));
        fill.GradientStops.Add(new GradientStop(Color.FromRgb(0xEC, 0xEC, 0xEC), .55));
        fill.GradientStops.Add(new GradientStop(Color.FromRgb(0xC2, 0xC2, 0xC2), 1));
        Draw(letters, dc =>
        {
            dc.DrawGeometry(Frozen(fill), null, shape);
            dc.DrawGeometry(shine, null, shape);
        });
        letters.OpacityMask = reveal;

        BuildBeam();
        Add(fps, fpsWide, fpsNear, fpsText);
        Add(word, bloom, fringe, letters, beam, fps);
        return width;
    }

    static Geometry Moved(Geometry g, double dx)
    {
        var moved = g.Clone();
        moved.Transform = new TranslateTransform(dx, 0);
        return Frozen(moved);
    }

    const double BandBefore = 10, BandAfter = 3; // percent of the word's width, before and after the beam

    /// <summary>The strip of colour at the beam: it grows from 9 % to 2 % before it and ends 2 % after it. Each colour's strip
    /// is moved with its letters (2 px), so the part they share turns from red to cyan.</summary>
    static LinearGradientBrush Band(double width, double red, double cyan)
    {
        static double Strength(double at) => .8 * .6 * Math.Max(0, Math.Min((at + 9) / 7, (2 - at) / 4));
        static byte Channel(double r, double c, double alpha) => (byte)Math.Round(255 * (1 - (1 - r) * (1 - c)) / alpha); // "screen"
        return Horizontal([.. Enumerable.Range(0, 27).Select(i =>
        {
            double at = i / 26.0 * (BandBefore + BandAfter) - BandBefore, shift = 2 / width * 100;
            double r = red * Strength(at + shift), c = cyan * Strength(at - shift), alpha = 1 - (1 - r) * (1 - c);
            if (alpha == 0) return (Color.FromArgb(0, 255, 255, 255), i / 26.0);
            return (Color.FromArgb((byte)Math.Round(alpha * 255), Channel(r, c * 80 / 255, alpha), Channel(r * 80 / 255, c * 220 / 255, alpha),
                Channel(r * 80 / 255, c, alpha)), i / 26.0);
        })]);
    }

    void Fringe(Geometry a, Geometry b, GeometryCombineMode mode, LinearGradientBrush brush)
    {
        bands.Add(brush);
        var part = Frozen(Geometry.Combine(a, b, mode, null, .05, ToleranceType.Absolute));
        var v = new DrawingVisual();
        Draw(v, dc => dc.DrawGeometry(brush, null, part));
        fringe.Children.Add(v);
    }

    void BuildBeam()
    {
        var core = new Rect(0, -.34 * WordHeight, 2, 1.68 * WordHeight);
        Color pale = Color.FromRgb(0xFF, 0xF8, 0xEA), clear = Alpha(pale, 0);
        var light = new DrawingVisual(); // the design's two box shadows
        Draw(light, dc =>
        {
            foreach (var (spread, sigma, color) in new[] { (10, 23, Alpha(Amber, .4)), (2, 6, Color.FromArgb(204, 255, 222, 160)) })
            {
                var body = Rect.Inflate(core, spread, spread);
                var around = Rect.Inflate(body, 3 * sigma, 3 * sigma);
                dc.DrawImage(Baked(b => b.DrawRectangle(Solid(color), null, body), sigma, around), around);
            }
        });
        var ray = new DrawingVisual();
        var shade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (c, at) in new[] { (clear, 0), (pale, .22), (pale, .78), (clear, 1) }) shade.GradientStops.Add(new GradientStop(c, at));
        Draw(ray, dc => dc.DrawRectangle(Frozen(shade), null, core));
        Add(beam, light, ray);
    }

    /// <summary>The graph with its grid, area, line, ring, dot and counter. Returns the line's path.</summary>
    PathGeometry BuildGraph(out Pen pen)
    {
        var points = new List<Point>();
        double y = 84;
        for (int i = 0; i <= 34; i++)
        {
            y = Math.Clamp(y - 2 + Math.Sin(i * 1.9) * 6 + Math.Cos(i * .7) * 3, 12, 88);
            points.Add(new Point(i * GraphWidth / 34, y));
        }
        points[^1] = new Point(GraphWidth, 2); // it ends going up, at its highest point
        PathGeometry Curve(bool area)
        {
            var f = new PathFigure { StartPoint = points[0], IsClosed = area, IsFilled = area };
            foreach (var (p, c) in points.Zip(points.Skip(1)))
                f.Segments.Add(new BezierSegment(new Point((p.X + c.X) / 2, p.Y), new Point((p.X + c.X) / 2, c.Y), c, true));
            if (area) f.Segments.Add(new PolyLineSegment([new Point(GraphWidth, GraphBase), new Point(0, GraphBase)], true));
            return Frozen(new PathGeometry([f]));
        }
        PathGeometry curve = Curve(false), below = Curve(true);

        var grid = new DrawingVisual();
        var faint = Solid(Color.FromArgb(14, 255, 255, 255));
        Draw(grid, dc =>
        {
            dc.DrawLine(Frozen(new Pen(faint, 1)), new Point(0, GraphBase), new Point(GraphWidth, GraphBase));
            var dashed = Frozen(new Pen(faint, 1) { DashStyle = new DashStyle([2, 6], 0), DashCap = PenLineCap.Flat });
            dc.DrawLine(dashed, new Point(0, 62), new Point(GraphWidth, 62));
            dc.DrawLine(dashed, new Point(0, 30), new Point(GraphWidth, 30));
        });

        var fill = new LinearGradientBrush(Alpha(Amber, .38), Alpha(Amber, 0), new Point(0, below.Bounds.Top), new Point(0, GraphBase)) { MappingMode = BrushMappingMode.Absolute };
        Draw(area, dc => dc.DrawGeometry(Frozen(fill), null, below));
        area.Clip = graphClip;

        var stroke = Horizontal((Alpha(Amber, .12), 0), (Amber, .55), (Color.FromRgb(0xFF, 0xDC, 0x94), 1));
        stroke.EndPoint = new Point(GraphWidth, 0);
        Frozen(stroke);
        Pen Stroke(double width) => new(stroke, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        var strokePen = pen = Stroke(LineWidth);
        var sharp = new DrawingVisual { Clip = graphClip };
        Draw(sharp, dc => dc.DrawGeometry(null, strokePen, curve));
        // Baked at its widest; Update fades it in step with the line's width, which looks the same.
        var wide = Stroke(LineWidthLit);
        var around = Rect.Inflate(curve.GetRenderBounds(wide), 3 * LineGlow, 3 * LineGlow);
        var blurred = Baked(dc => dc.DrawGeometry(null, wide, curve), LineGlow, around);
        Draw(lineGlow, dc => dc.DrawImage(blurred, around));
        lineGlow.OpacityMask = glowEnd;

        Draw(ring, dc => dc.DrawGeometry(null, ringPen, ringShape));
        Draw(dot, dc =>
        {
            var c = Color.FromRgb(0xFF, 0xF6, 0xE0);
            Halo(dc, 4.5, 3.2, c);
            dc.DrawEllipse(Solid(c), null, new Point(), 4.5, 4.5);
        });
        Add(graph, grid, area, lineGlow, sharp, ring, dot, counter);
        return curve;
    }

    /// <summary>A blurred drawing as a ready bitmap covering <paramref name="part"/>, so its blur costs nothing per frame.</summary>
    static BitmapSource Baked(Action<DrawingContext> draw, double sigma, Rect part)
    {
        var v = new DrawingVisual { Effect = new BlurEffect { Radius = 3 * sigma } };
        Draw(v, draw);
        int w = (int)Math.Ceiling(part.Width), h = (int)Math.Ceiling(part.Height);
        double sx = w / part.Width, sy = h / part.Height;
        var fit = new ContainerVisual { Transform = new MatrixTransform(sx, 0, 0, sy, -part.X * sx, -part.Y * sy) };
        fit.Children.Add(v);
        var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(fit);
        return Frozen(bmp);
    }

    /// <summary>Sets a blur of this sigma (WPF's radius is three times it), or none.</summary>
    static void Blur(ContainerVisual v, BlurEffect blur, double sigma)
    {
        blur.Radius = 3 * sigma;
        var effect = sigma > .01 ? blur : null;
        if (v.Effect != effect) v.Effect = effect;
    }

    static void Add(ContainerVisual parent, params Visual[] children)
    {
        foreach (var c in children) parent.Children.Add(c);
    }

    static void Draw(DrawingVisual v, Action<DrawingContext> draw)
    {
        using var dc = v.RenderOpen();
        draw(dc);
    }

    static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    static Color Alpha(Color c, double a) => Color.FromArgb((byte)Math.Round(a * 255), c.R, c.G, c.B);
    static SolidColorBrush Solid(Color c) => Frozen(new SolidColorBrush(c));

    static RadialGradientBrush Radial(Point centre, double rx, double ry, params (Color, double)[] stops) =>
        Frozen(new RadialGradientBrush(Stops(stops)) { MappingMode = BrushMappingMode.Absolute, Center = centre, GradientOrigin = centre, RadiusX = rx, RadiusY = ry });

    /// <summary>Not frozen: the caller places it with StartPoint and EndPoint.</summary>
    static LinearGradientBrush Horizontal(params (Color, double)[] stops) =>
        new(Stops(stops)) { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };

    static GradientStopCollection Stops((Color, double)[] stops) => new(stops.Select(s => new GradientStop(s.Item1, s.Item2)));

    static FormattedText Text(string s, Typeface face, double size) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Brushes.White, 1);

    /// <summary>The bold face of a font, or of the second one where Windows does not have the first.</summary>
    static Typeface Face(string name, string fallback) =>
        new(new FontFamily($"{name}, {fallback}"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
}
