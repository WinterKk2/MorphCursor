using System.Numerics;

namespace MorphCursor.Core;

public enum KeyboardEffect
{
    Keycap,
    Symbols,
    KeyGlyph
}

// The overlay and both renderers share
// the same dispatcher. Only live sprites are exposed, never an input log.
public sealed class KeyBurst
{
    public const int Capacity = 20;
    public const float Lifetime = .54f;
    public const string Symbols = "✦✧★☆♥♪♫◆◇✿✶❖☀♡♣♠";
    public const byte FirstSymbol = 0xc0;
    public readonly record struct Sprite(byte Code, float Age, Vector2 Velocity, float Tilt, byte Tint, bool Glint,
        KeyOrigin Source = default)
    {
        public Vector2 ScreenPosition => Source.Center + Offset * Source.Scale;

        // Closed-form drag and gravity like the finder stars. Start at the
        // optical centre with no initial displacement, regardless of FPS.
        public Vector2 Offset
        {
            get
            {
                var d = (1 - MathF.Exp(-1.8f * Age)) / 1.8f;
                return Velocity * d + new Vector2(0, (Age - d) * (85 / 1.8f));
            }
        }
    }
    private readonly Sprite[] _items = new Sprite[Capacity];
    private int _count;
    private int _phase;
    public ReadOnlySpan<Sprite> Items => _items.AsSpan(0, _count);
    public bool HasNative
    {
        get
        {
            foreach (var item in Items)
                if (item.Source.Native) return true;
            return false;
        }
    }

    internal void Spawn(byte code, bool random, KeyOrigin source)
    {
        // A short opening spray, then one new glyph per press. Only the
        // selected key is shown in literal mode, flanked by two tiny glints.
        var count = _count == 0 ? 3 : 1;
        for (int i = 0; i < count; i++)
            Emit(code, random, !random && i != 0, source);
    }

    private void Emit(byte code, bool random, bool glint, KeyOrigin source)
    {
        var rng = Random.Shared;
        if (glint) code = FirstSymbol;
        if (random)
        {
            var index = rng.Next(Symbols.Length);
            if (_count != 0 && _items[_count - 1].Code == FirstSymbol + index)
                index = (index + 1) % Symbols.Length;
            code = (byte)(FirstSymbol + index);
        }
        // The same golden angle as FinderStars avoids bunching along one axis.
        var angle = -1.83f + (_phase++ % 89) * 2.3999632f;
        var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        if (_count == Capacity)
        {
            Array.Copy(_items, 1, _items, 0, Capacity - 1);
            _count--;
        }
        var velocity = direction * (156 + 35 * rng.NextSingle()) - new Vector2(0, 28);
        _items[_count++] = new(code, 0, velocity, (_phase % 2 == 0 ? 1 : -1) * (24 + rng.NextSingle() * 28),
            (byte)rng.Next(3), glint, source);
    }

    internal void Step(float dt)
    {
        int live = 0;
        for (int i = 0; i < _count; ++i)
        {
            var p = _items[i];
            if (p.Age + dt < Lifetime) _items[live++] = p with { Age = p.Age + dt };
        }
        Array.Clear(_items, live, _count - live);
        _count = live;
    }

    internal void Clear()
    {
        Array.Clear(_items, 0, _count);
        _count = 0;
    }
}
