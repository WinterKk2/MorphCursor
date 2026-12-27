using System.Numerics;

namespace MorphCursor.Core;

public readonly record struct KeycapBounds(float Left, float Top, float Right, float Bottom);

// The set only owns visible keycaps. Their targets and origins are fixed
// at key-down, so a later key can never retarget an animation in flight.
public sealed class KeycapSet
{
    private static readonly Vector2[] Directions = Enumerable.Range(0, 16)
        .Select(i => new Vector2(MathF.Cos(i * MathF.PI / 8), MathF.Sin(i * MathF.PI / 8))).ToArray();
    private KeycapFrame[] _items = new KeycapFrame[16];
    private int _count;
    private int _phase = Random.Shared.Next(16);
    public ReadOnlySpan<KeycapFrame> Items => _items.AsSpan(0, _count);
    public bool HasNative
    {
        get
        {
            foreach (var item in Items)
                if (item.Source.Native) return true;
            return false;
        }
    }

    internal void Spawn(byte code, KeyOrigin source, KeycapBounds bounds, double size, int revision)
    {
        // More than 290 simultaneous key-downs/sec would otherwise allow
        // unbounded drawing work. Don't evict a visible key under overload.
        if (_count == 128) return;
        if (_count == _items.Length) Array.Resize(ref _items, _items.Length * 2);
        var key = new KeycapFrame(code) { Source = source, Revision = revision };
        var target = ChooseTarget(key, bounds, (float)size);
        _items[_count++] = key with { Target = target };
    }

    private static float HalfWidth(byte code) => code switch
    {
        KeycapFrame.Mask or >= 0x30 and <= 0x5a or >= 0x25 and <= 0x28 => 15,
        0x20 or 0x0d or 0x10 or 0x24 or 0x22 => 28,
        _ => 23
    };

    private Vector2 ChooseTarget(KeycapFrame key, KeycapBounds bounds, float size)
    {
        static float Scale(KeyOrigin origin) => origin.Scale > 0 ? origin.Scale : 1;
        var scale = Scale(key.Source) * size;
        var halfWidth = HalfWidth(key.Code);
        var phase = _phase;
        _phase = (_phase + 7) & 15;
        var best = Vector2.Zero;
        var minCost = float.PositiveInfinity;
        // Prefer the inner ring. Try the outer one if adjacent labels
        // would collide. Compare screen positions, not just angular slots.
        for (int ring = 0; ring < 2; ring++)
        for (int n = 0; n < Directions.Length; n++)
        {
            var direction = Directions[(phase + n * 7) & 15];
            var offset = direction * (ring == 0 ? 46 : 66);
            var center = key.Source.Center + offset * scale;
            float cost = ring * 1.5f + n * .06f;
            if (direction.X > .2f && direction.Y > .2f) cost += .5f;
            if (bounds.Right > bounds.Left && bounds.Bottom > bounds.Top)
            {
                var x = Math.Min(center.X - bounds.Left, bounds.Right - center.X) / scale;
                var y = Math.Min(center.Y - bounds.Top, bounds.Bottom - center.Y) / scale;
                cost += (Math.Max(0, halfWidth + 6 - x) + Math.Max(0, 22 - y)) * 1000;
            }
            if (cost >= minCost) continue;
            foreach (var other in Items)
            {
                var os = Scale(other.Source) * size;
                var diff = Vector2.Abs(center - (other.Source.Center + other.Target * os));
                var gap = Math.Max(diff.X / ((halfWidth + 2) * scale + (HalfWidth(other.Code) + 2) * os),
                    diff.Y / (16 * (scale + os)));
                if (gap < 1) cost += (1 - gap) * 80 + 4;
                if (cost >= minCost) break;
            }
            if (cost < minCost) (best, minCost) = (offset, cost);
            if (minCost == 0) return best;
        }
        return best;
    }

    internal bool Step(float dt)
    {
        var live = 0;
        var changed = false;
        foreach (var cap in Items)
        {
            float age = cap.Age + dt;
            changed |= cap.Age < .115f || age > .275f;
            if (age < KeycapFrame.Lifetime) _items[live++] = cap with { Age = age };
        }
        Array.Clear(_items, live, _count - live);
        _count = live;
        return changed;
    }

    internal void Clear()
    {
        Array.Clear(_items, 0, _count);
        _count = 0;
    }
}
