using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace FargoGuide;

/// <summary>An arrow with a long swing, one with a short tail, or the head alone.</summary>
public enum ArrowLine { Long, Short, Head }

/// <summary>Arrows of the book: those that turn the pages, those of the unfolding lists, and those that lead from a thing to a word. All are drawn by the pen.</summary>
internal static partial class Book
{
	/// <summary>For the tests: a kind of arrow in place of the chosen one.</summary>
	internal static int ArrowLook = -1;
	private static ArrowLine Kind => ArrowLook >= 0 ? (ArrowLine)ArrowLook : GuideConfig.Instance.PageArrow;

	private static readonly Dictionary<string, Quill.Drawn> drawn = new();

	private static Vector2 Bow(Vector2 a, Vector2 m, Vector2 b, float t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * m + t * t * b;
	private static Vector2 Spin(Vector2 v, float a) => new(v.X * MathF.Cos(a) - v.Y * MathF.Sin(a), v.X * MathF.Sin(a) + v.Y * MathF.Cos(a));

	/// <summary>The line runs to the point and turns back into the head without lifting the pen, so the head always looks where the line goes. The other half of the head begins at the same point.</summary>
	/// <param name="line">Start, middle and point of the line. Null when there is only a head.</param>
	private static Quill.Drawn Shaft(Vector2[] line, Vector2 tip, Vector2 dir, float head, float open, out Vector2 corner, out Vector2 size)
	{
		// both halves bend a little outwards, like the feathers of a pen stroke
		Vector2 Half(float side, float k, float t)
		{
			Vector2 end = tip - Spin(dir, side * open) * head * k, mid = tip - Spin(dir, side * open * .62f) * head * k * .52f;
			return Bow(tip, mid, end, t);
		}
		const int N = 12;
		var first = new List<Vector2>();
		if (line != null)
			for (int i = 0; i < 24; i++)
				first.Add(Bow(line[0], line[1], line[2], i / 24f));
		else
			for (int i = N; i > 0; i--)
				first.Add(Half(-1, 1, i / (float)N));
		for (int i = 0; i <= N; i++)
			first.Add(Half(1, .94f, i / (float)N));
		var second = line == null ? null : Enumerable.Range(0, N + 1).Select(i => Half(-1, 1, 1 - i / (float)N)).ToList();
		var all = second == null ? first : first.Concat(second).ToList();
		// the box is a little larger than the drawing, so that nothing is ever flat
		Vector2 lo = new(all.Min(v => v.X) - 6, all.Min(v => v.Y) - 6), hi = new(all.Max(v => v.X) + 6, all.Max(v => v.Y) + 6), box = hi - lo;
		(corner, size) = (lo, box);
		Quill.Stroke S(List<Vector2> l) => new() { w = 1, x = l.Select(v => (v.X - lo.X) / box.X).ToArray(), y = l.Select(v => (v.Y - lo.Y) / box.Y).ToArray() };
		return new Quill.Drawn { A = box.X / box.Y, S = second == null ? new[] { S(first) } : new[] { S(first), S(second) } };
	}

	private static readonly Dictionary<ArrowLine, (Quill.Drawn d, Vector2 at, Vector2 size)> turners = new();

	/// <summary>The arrow at the foot of the page. Its middle is at zero, it looks to the right.</summary>
	private static (Quill.Drawn d, Vector2 at, Vector2 size) Turned(ArrowLine kind)
	{
		if (turners.TryGetValue(kind, out var t))
			return t;
		Vector2 at, size;
		Quill.Drawn d;
		if (kind == ArrowLine.Head)
			d = Shaft(null, new Vector2(8, 0), Vector2.UnitX, 20, .74f, out at, out size);
		else
		{
			var l = kind == ArrowLine.Long ? new Vector2[] { new(-26, 6), new(-4, -9), new(25, 0) } : new Vector2[] { new(-13, 3), new(0, -4), new(14, 0) };
			d = Shaft(l, l[2], Vector2.Normalize(l[2] - l[1]), kind == ArrowLine.Long ? 16 : 15, .60f, out at, out size);
		}
		return turners[kind] = (d, at, size);
	}

	private static readonly float[] lifted = new float[2];

	/// <summary>Arrow to the next or to the previous page.</summary>
	private static bool Turner(bool next, string tip)
	{
		float cx = next ? 946 : 54, cy = 545;
		bool on = In(cx - 32, cy - 24, 64, 48);
		ref float l = ref lifted[next ? 1 : 0];
		Glide(ref l, on ? 1 : 0, .25f);
		var kind = Kind;
		var (d, at, size) = Turned(kind);
		float x = next ? at.X : -at.X - size.X, go = (next ? 1 : -1) * l * 4;
		Sketched(new Pose("^turn" + (int)kind, size.X, size.Y, !next, 3, 0, kind == ArrowLine.Head ? 2.7f : 2.2f), cx + x + go, cy + at.Y, Color.Lerp(Nib, Red, l), d);
		if (on)
			HoverText = tip;
		return on && Clicked();
	}

	/// <summary>Sign of an unfolding list. It turns down while the list opens.</summary>
	/// <param name="open">0 closed, 1 open.</param>
	private static void Folder(float open, float cx, float cy, Color c)
	{
		if (!turners.TryGetValue((ArrowLine)9, out var t))
		{
			var d = Shaft(null, new Vector2(5, 0), Vector2.UnitX, 12.5f, .74f, out var at, out var size);
			turners[(ArrowLine)9] = t = (d, at, size);
		}
		var (th, pv) = (Th, Pivot);
		(Th, Pivot) = (open * MathHelper.PiOver2, new Vector2(cx, cy));
		Sketched(new Pose("^fold", t.size.X, t.size.Y, false, 5, 0, 2.3f), cx + t.at.X, cy + t.at.Y, c, t.d);
		(Th, Pivot) = (th, pv);
	}

	private static readonly Dictionary<(int, int, int, int, int), (Quill.Drawn d, Vector2 at, Vector2 size)> ways = new();

	/// <summary>Curved arrow. A positive bend goes to the left of the direction.</summary>
	public static void Arrow(float x0, float y0, float x1, float y1, float bend, Color c, float w = 1.9f, int seed = 0)
	{
		float dx = x1 - x0, dy = y1 - y0, len = MathF.Sqrt(dx * dx + dy * dy);
		if (len < 4)
			return;
		var key = ((int)MathF.Round(dx), (int)MathF.Round(dy), (int)(bend * 100), seed % 7, (int)(w * 10));
		if (!ways.TryGetValue(key, out var a))
		{
			if (ways.Count > 600)
				ways.Clear();
			Vector2 b = new(dx, dy), m = b / 2 + new Vector2(dy, -dx) * bend;
			var d = Shaft(new[] { Vector2.Zero, m, b }, b, Vector2.Normalize(b - m), Math.Clamp(len * .26f, 7, 13), .56f + seed % 3 * .03f, out var at, out var size);
			ways[key] = a = (d, at, size);
		}
		Sketched(new Pose($"→{key}", a.size.X, a.size.Y, false, seed % 7, 0, w * .92f), x0 + a.at.X, y0 + a.at.Y, c, a.d);
	}
}
