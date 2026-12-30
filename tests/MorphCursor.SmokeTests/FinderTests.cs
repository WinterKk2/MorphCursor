using System.Numerics;
using System.Text.Json;
using MorphCursor.Core;
using MorphCursor.App.Interop;

internal static class FinderTests
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static Vector2 Shake(double t) =>
        new((float)(82 * Math.Sin(9 * Math.PI * t)), 0);

    private static FinderFrame[] Sample(CursorSettings settings, Func<double, Vector2> path,
        int fps = 120, double dpi = 1, double duration = 2, bool blocked = false)
    {
        var finder = new PointerFinder();
        return Enumerable.Range(0, (int)(fps * duration)).Select(i =>
            finder.Step(path(i / (double)fps) * (float)dpi, 1d / fps, dpi, settings, blocked)).ToArray();
    }

    public static void Recognition()
    {
        foreach (int fps in new[] { 30, 60, 90, 120, 144, 165, 240 })
        foreach (double dpi in new[] { 1, 1.25, 1.5, 2, 2.5 })
        foreach (bool vertical in new[] { false, true })
        {
            var frames = Sample(new(), t => vertical ? new(0, Shake(t).X) : Shake(t), fps, dpi, .6);
            var first = Array.FindIndex(frames, f => f.Active);
            Require(first > .35 * fps && first < .56 * fps, $"gesture at {fps} Hz/{dpi}× frame {first}");
            Require(frames.Max(f => f.Scale) > 2.6, "missing elastic enlargement");
        }
    }

    public static void Circle()
    {
        foreach (int fps in new[] { 30, 60, 120, 144, 240 })
        foreach (int dir in new[] { 1, -1 })
        foreach (float ratio in new[] { 1f, .65f, .45f })
        foreach (int rate in new[] { 9, 16, 28, 36 })
        {
            var frames = Sample(new(), t => new Vector2((float)Math.Cos(rate * t),
                (float)(dir * Math.Sin(rate * t)) * ratio) * 110, fps, 1.5, 1.2);
            Require(!frames.Any(f=> f.Active), $"loop caused false trigger {fps} Hz / {ratio} / {rate}");
        }
        var diagonal = Sample(new(), t => new Vector2(.707f, .707f) * Shake(t).X);
        Require(diagonal.Any(f=>f.Active),"diagonal shake was missed");
        var correction = Sample(new(), t => Shake(Math.Min(t,.37)));
        Require(!correction.Any(f=>f.Active), "incomplete gesture fired");
    }

    public static void Momentum()
    {
        foreach (int fps in new[] { 60, 120, 144, 240 })
        {
            FinderFrame[] Run(float amplitude) =>
                Sample(new(), t => Shake(Math.Min(t, 2d / 3)) * amplitude, fps, 1, 2);
            var slow = Run(.81f);
            var fast = Run(2.4f);
            Require(slow.Any(f => f.Active), "lighter shake must still work");
            Require(fast.Max(f => f.Scale) > slow.Max(f=>f.Scale) + .1, "same size regardless of speed");
            Require(fast.Max(f=>f.Jelly.Lag.Length()) > slow.Max(f=>f.Jelly.Lag.Length())+.07, "no extra stretch");
            Require(Array.FindLastIndex(slow, f => f.Active) > Array.FindLastIndex(fast, f => f.Active),
                "fast motion did not spring back quicker");
            Require(fast[^1] == FinderFrame.Rest && slow[^1] == FinderFrame.Rest, "failed to rest");
        }
    }

    public static void NoFalseTriggers()
    {
        foreach (Func<double, Vector2> path in new Func<double, Vector2>[] {
            t => new((float)t * 4950, 0),
            t => new((float)(450 * Math.Sin(6 * t)), 0),
            t => new((float)(11 * Math.Sin(81 * t)), (float)(9 * Math.Cos(63 * t))),
            t => Shake(t * .24), t => new(86, 99), t => new(t < .4 ? 300 : -1600, 123)
        })
            Require(Sample(new(), path).All(f => !f.Active), "fired on a normal movement");
        Require(Sample(new(), Shake, blocked: true).All(f => !f.Active), "fired during drag or fullscreen");
        Require(Sample(new() { FinderEnabled = false }, Shake).All(f => !f.Active), "disabled finder fired");
    }

    public static void Options()
    {
        foreach (int zoom in Enumerable.Range(2,6))
        {
            var amplitudes = new List<float>();
            foreach (int strength in new[] { 1, 2, 3 })
            {
                var settings = new CursorSettings { FinderZoom=zoom, FinderElasticity=strength };
                var frames = Sample(settings, t => Shake(Math.Min(t, 2d / 3)));
                Require(frames.Max(f=>f.Scale)<=zoom && frames[108].Scale>1+.35*(zoom-1) && frames[108].Scale<1+.6*(zoom-1),"base zoom");
                amplitudes.Add(frames.Where(f=>f.Active).Sum(f=>f.Jelly.Lag.Length()));
                Require(frames[^1] == FinderFrame.Rest,"unfinished response");
            }
            Require(amplitudes[2]>amplitudes[1] && amplitudes[1]>amplitudes[0], "indistinguishable profiles");
        }
    }

    public static void Shape()
    {
        var spine = new Vector2(10,13);
        foreach (int fps in new[]{30,60,120,144,240})
        for(int angle=0; angle<360; angle+=15)
        {
            var axis = new Vector2(MathF.Cos(angle*MathF.PI/180),MathF.Sin(angle*MathF.PI/180));
            var frames = Sample(new() { FinderElasticity=3 }, t => axis * Shake(Math.Min(t,1)).X*2, fps);
            foreach (var frame in frames)
            {
                var j=frame.Jelly;
                Require(j.WarpArrow(Vector2.Zero,spine)==Vector2.Zero, "tip moved");
                Require(j.WarpRadial(Vector2.Zero)==Vector2.Zero, "center moved");
                Require(j.Strain.Length()<=1.0001 && j.Lag.Length()<=1.0001, "unbounded stress");
                var x=j.WarpRadial(Vector2.UnitX);
                var y=j.WarpRadial(Vector2.UnitY);
                Require(Math.Abs(x.X*y.Y-x.Y*y.X-1)<.001, "lost dot area");
                var a=j.WarpArrow(new Vector2(4,17),spine);
                var b=j.WarpArrow(new Vector2(16,9),spine);
                Require(b.X*a.Y-b.Y*a.X>64 && a.Length()<48 && b.Length()<48, "inverted or collapsed wing");
            }
        }
    }

    public static void Rebound()
    {
        foreach (int fps in new[]{30,60,120,144,240})
        {
            var frames=Sample(new(), t=>Shake(Math.Min(t,1)),fps);
            Require(frames.Take(fps).Any(f=>f.Jelly.Strain.X>.20),"missing extension");
            Require(frames.Take(fps).Any(f=>f.Jelly.Strain.X<-.03),"missing compression");
            var after=frames.Skip(fps).Take(fps/3).Select(f=>f.Jelly.Lag.X).ToArray();
            Require(after.Min()<-.045 && after.Max()>.045,"lost inertial rebound");
            Require(frames[(int)(1.57*fps)].Jelly.Lag.Length()<.04,"tail never settled");
            Require(frames[^1]==FinderFrame.Rest,"failed to return");
        }
    }

    public static void ScaleAndTiming()
    {
        var reference=Sample(new(), t=>Shake(Math.Min(t,1)),120);
        foreach(double dpi in new[] {1.25,1.5,2,2.5})
        {
            var run=Sample(new(), t=>Shake(Math.Min(t,1)),120,dpi);
            for(int i=0;i<run.Length;i++)
                Require(Vector2.Distance(reference[i].Jelly.Lag,run[i].Jelly.Lag)<.001,"DPI drift");
        }
        var finder=new PointerFinder();
        double time=0;
        for(int i=0;i<180;i++)
        {
            double dt=i%7==0?.041:1d/144;
            time+=dt;
            var f=finder.Step(Shake(Math.Min(time,.98)),dt,1,new());
            Require(f.Scale>=.8 && f.Scale<=7 && float.IsFinite(f.Jelly.Lag.X),"frame variation");
        }
        Require(finder.Frame==FinderFrame.Rest,"stall recovery");
    }

    public static void Interruptions()
    {
        var f = new PointerFinder();
        var settings = new CursorSettings();
        for (int i = 0; i < 80; i++) f.Step(Shake(i / 120d), 1d / 120, 1, settings);
        Require(f.Frame.Active, "missing shake");
        for (int i = 0; i < 15; i++) f.Step(Vector2.Zero, 1d / 120, 1, settings);
        Require(f.Step(Vector2.Zero, 1d / 120, 1, settings, true) == FinderFrame.Rest, "blocked by system");
        for (int i = 0; i < 65; i++) f.Step(Shake(i / 120d), 1d / 120, 1, settings);
        Require(f.Frame.Active && f.Step(Vector2.Zero, .8, 1, settings) == FinderFrame.Rest, "resume after stall");
        for (int i = 0; i < 65; i++) f.Step(Shake(i / 120d), 1d / 120, 1, settings);
        Require(f.Frame.Active && f.Step(Vector2.Zero, .01, 1, settings with {FinderEnabled=false})
            == FinderFrame.Rest, "interrupt by main switch");
    }

    public static void DownFlags()
    {
        for (int i=0; i<5; i++)
        {
            var down = (ushort)(1 << (2 * i));
            var up = (ushort)(down << 1);
            Require(FinderInterrupt.IsDown(0,0,down), $"button {i+1} did not interrupt");
            Require(!FinderInterrupt.IsDown(0,0,up), "button release interrupted");
        }
        Require(!FinderInterrupt.IsDown(0,0,0) && !FinderInterrupt.IsDown(0,0,0xc00), "move or scroll");
        Require(FinderInterrupt.IsDown(1,0,0) && FinderInterrupt.IsDown(1,2,0), "keyboard press");
        Require(!FinderInterrupt.IsDown(1,1,0) && !FinderInterrupt.IsDown(1,3,0), "key up");
        Require(!FinderInterrupt.IsDown(2,0,1), "unknown HID");
    }

    public static void LinearZoom()
    {
        foreach (int max in Enumerable.Range(2,6))
        {
            for (int i=0;i<=12;i++)
            {
                var expected=1+(max-1)*Math.Min(1,i/10d);
                Require(Math.Abs(PointerFinder.ZoomAtSpeed(i*300,max)-expected)<.00001, "nonlinear scale");
            }
        }
        foreach(int fps in new[] {30,60,120,144,240})
        {
            var f=new PointerFinder();
            var cfg=new CursorSettings { FinderZoom=7 };
            double dt=1d/fps;
            for(int i=0;i<fps;i++) f.Step(Shake(i*dt),dt,1,cfg);
            Vector2 p=Vector2.Zero;
            foreach(int speed in new[]{750,1500,2250,3000,5000,1500})
            {
                for(int i=0; i<fps; i++)
                {
                    p.X+=(float)(speed*dt);
                    f.Step(p,dt,1,cfg);
                }
                Require(Math.Abs(f.Frame.Scale-PointerFinder.ZoomAtSpeed(speed,7))<.015,
                    $"wrong scale at {speed} DIP/s: {f.Frame.Scale}");
            }
        }
    }

    public static void ClickEase()
    {
        foreach(int fps in new[]{30,60,120,144,240})
        foreach(bool held in new[]{true,false})
        {
            var f=new PointerFinder();
            var cfg=new CursorSettings();
            var dt=1d/fps;
            for(int i=0;i<2*fps;i++) f.Step(Shake(i*dt)*3, dt,1,cfg);
            var start=f.Frame;
            Require(start.Scale>6.7, "need a full-sized test cursor");
            var p=f.Step(Vector2.Zero,dt,1,cfg,pressed:true);
            Require(p.Retracting && !p.EmitStars && p.Scale==start.Scale && p.Jelly==start.Jelly,
                "first click frame snapped");
            int n=0;
            while(p.Active && n<fps)
            {
                var next=f.Step(new Vector2(n*20,0),dt,1,cfg,pressed:held);
                Require(next.Scale<=p.Scale+.00001 && next.Scale>=1 && !next.EmitStars,"retraction reversed");
                if (++n*dt<.10) Require(next.Scale>1.25,"transition ended too early");
                p=next;
            }
            Require(!p.Active && n*dt>=.149 && n*dt<=.151+dt,"duration or held button restart");
        }
    }

    public static void StarTiming()
    {
        foreach(int fps in new[]{30,60,120,144,240})
        {
            var cfg = new CursorSettings { FinderHoldSeconds = 2 };
            var frames=Sample(cfg,t=>Shake(Math.Min(2,t)),fps,1,4.5);
            var start=Array.FindIndex(frames,f=>f.EmitStars);
            Require(start>=fps*1.10 && start<fps*1.45,$"star delay {fps} Hz frame {start}");
            // Dizzy afterglow keeps emitting stars briefly after stopping, then ceases.
            Require(frames[(int)(2.35*fps)].EmitStars,$"missing dizzy afterglow at {fps} Hz");
            Require(!frames[(int)(3.15*fps)].EmitStars,$"dizzy afterglow did not end at {fps} Hz");
            Require(!Sample(new(){FinderStars=false},Shake,fps).Any(f=>f.EmitStars),"switch off");
            Require(!Sample(new(),t=>t<.7 ? Shake(t) : Shake(.7)+new Vector2((float)(t-.7)*1500,0),fps)
                .Any(f=>f.EmitStars),"continued straight movement earned stars");
            Require(!Sample(new(),t=>Shake(Math.Min(t,.80)),fps).Any(f=>f.EmitStars),"short gesture earned stars");
        }
    }

    public static void StarLifetime()
    {
        var stars=new FinderStars();
        var frames=Sample(new(),t=>Shake(Math.Min(2,t)),120,1,3);
        int peak=0;
        foreach(var frame in frames)
        {
            stars.Step(frame,1d/120,.75,true);
            peak=Math.Max(peak,stars.Visible.Length);
            foreach(var star in stars.Visible)
            {
                Require(star.Offset.Length()+star.Radius<150 && star.Opacity is >=0 and <=1,
                    "invalid star size/position");
            }
        }
        Require(peak is >=4 and <=9 && stars.Visible.Length==0,"star pool lifetime");
        stars.Step(new FinderFrame(7,default,true){ EmitStars=true, StarOpacity=1 },.016,3,true);
        Require(stars.Visible.Length>0,"no initial burst");
        stars.Step(FinderFrame.Rest,.016,3,true);
        Require(stars.Visible.Length==0,"stale particles");
    }

    public static void HoldDurationAndUntilMoved()
    {
        const int fps = 120;
        const double dt = 1d / fps;
        // Timed hold: 2s stays enlarged after stopping, then springs back.
        var timed = new CursorSettings { FinderZoom = 7, FinderHoldSeconds = 2 };
        var frames = Sample(timed, t => Shake(Math.Min(1.2, t)), fps, 1, 4.2);
        Require(frames[(int)(2.8 * fps)].Active && frames[(int)(2.8 * fps)].Scale > 3,
            "timed hold ended before 2s elapsed");
        Require(!frames[^1].Active, "timed hold did not settle after duration");

        // Until-moved hold: stays enlarged across long idle + tiny jitter, shrinks after deliberate move.
        var untilMoved = new CursorSettings { FinderZoom = 7, FinderHoldSeconds = CursorSettings.FinderHoldUntilMoved };
        var f = new PointerFinder();
        var stopPos = Shake(1.2);
        for (int i = 0; i < (int)(1.2 * fps); i++) f.Step(Shake(i * dt), dt, 1, untilMoved);
        Require(f.Frame.Active && f.Frame.Scale > 3, "need enlarged cursor before hold");
        for (int i = 0; i < 4 * fps; i++)
        {
            var jitter = new Vector2((float)Math.Sin(i * .3) * 3f, 0);
            f.Step(stopPos + jitter, dt, 1, untilMoved);
        }
        Require(f.Frame.Active && f.Frame.Scale > 3, "until-moved should survive idle and minor jitter");
        // Moving after a long hold must smoothly spring back from the held scale (no instant snap).
        var heldScale = f.Frame.Scale;
        var movedPos = stopPos + new Vector2(30, 0);
        f.Step(movedPos, dt, 1, untilMoved);
        Require(f.Frame.Active && f.Frame.Scale > heldScale * 0.8,
            $"until-moved snapped down too abruptly on first move frame: {f.Frame.Scale} vs {heldScale}");
        for (int i = 0; i < 6; i++) f.Step(movedPos + new Vector2((i + 1) * 4, 0), dt, 1, untilMoved);
        Require(f.Frame.Active && f.Frame.Scale > 2.0,
            $"until-moved lost shrink transition during movement: {f.Frame.Scale}");
        for (int i = 0; i < fps; i++) f.Step(movedPos + new Vector2(24, 0), dt, 1, untilMoved);
        Require(!f.Frame.Active, "until-moved should shrink after deliberate movement");

        // Click still retracts immediately during until-moved hold.
        for (int i = 0; i < (int)(1.2 * fps); i++) f.Step(Shake(i * dt), dt, 1, untilMoved);
        for (int i = 0; i < fps; i++) f.Step(stopPos, dt, 1, untilMoved);
        Require(f.Frame.Active, "still holding before click");
        for (int i = 0; i < (int)(.25 * fps); i++) f.Step(stopPos, dt, 1, untilMoved, pressed: i == 0);
        Require(!f.Frame.Active, "click must still retract during hold");
    }

    public static void Persistence()
    {
        var old=JsonSerializer.Deserialize<CursorSettings>("{}")!;
        Require(old.FinderZoom==7 && old.FinderStars && old.FinderEnabled && old.FinderElasticity==2 &&
            Math.Abs(old.FinderHoldSeconds - 0.3) < 0.001 && old.ExcludeFromCapture,"upgrade defaults");
        var settings=(old with {
            FinderZoom=99, FinderElasticity=99, FinderStars=false,
            FinderHoldSeconds=CursorSettings.FinderHoldUntilMoved,
            ExcludeFromCapture=false, Language=UiLanguage.English
        }).Normalize();
        Require(settings.FinderZoom==7 && settings.FinderElasticity==3 &&
            settings.FinderHoldSeconds == CursorSettings.FinderHoldUntilMoved &&
            (settings with { FinderHoldSeconds=99 }).Normalize().FinderHoldSeconds==10 &&
            (settings with { FinderHoldSeconds=0 }).Normalize().FinderHoldSeconds==0.3 &&
            (settings with { FinderElasticity=-1 }).Normalize().FinderElasticity==1, "range");
        var saved=JsonSerializer.Deserialize<CursorSettings>(JsonSerializer.Serialize(settings))!;
        var profiles=new PresetProfiles(saved);
        foreach(var p in Enum.GetValues<CursorPreset>())
        {
            var restored=profiles.Get(p,saved);
            Require(restored.FinderZoom==7 && !restored.FinderStars && restored.FinderElasticity==3 &&
                restored.FinderHoldSeconds == CursorSettings.FinderHoldUntilMoved &&
                !restored.ExcludeFromCapture && restored.Language == UiLanguage.English,
                "preset lost global finder/capture/language preference");
        }
        var themeJson = CursorThemeCodec.Serialize(settings);
        Require(!themeJson.Contains("excludeFromCapture", StringComparison.OrdinalIgnoreCase) &&
            !themeJson.Contains("\"language\"", StringComparison.OrdinalIgnoreCase),
            "portable theme should not export local capture or language settings");
    }
}
