using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FargoGuide;

/// <summary>
/// The pen of the book. A drawing is a list of strokes, not a picture, so every drawing has the same thin line however large it is,
/// and the same frog drawn twice is never the same: the hand trembles in another way, looks for the outline and leaves its first attempts.
/// Nothing here touches the game, so all of it runs on a thread of its own.
/// </summary>
internal static class Quill
{
	/// <summary>One movement of the hand. Points lie in a box from 0 to 1.</summary>
	internal struct Stroke { public float w; public float[] x, y; }

	/// <summary>A: width to height. Rings: the round masses a draughtsman starts from, as x, y, radius in heights. Axis: how the thing leans.</summary>
	internal class Drawn { public float A = 1, Axis; public Stroke[] S = Array.Empty<Stroke>(); public (float x, float y, float r)[] Rings = Array.Empty<(float, float, float)>(); }

	/// <summary>How much is left around a drawing for the traces of work, in units of the page.</summary>
	public const float Pad = 16;

	/// <summary>Reads all drawings from one small file.</summary>
	public static Dictionary<string, Drawn> Read(byte[] file)
	{
		using var r = new BinaryReader(new MemoryStream(file));
		int n = r.ReadInt32();
		var all = new Dictionary<string, Drawn>(n);
		for (int i = 0; i < n; i++)
		{
			string name = r.ReadString();
			var d = new Drawn { A = r.ReadSingle(), Axis = r.ReadSingle(), Rings = new (float, float, float)[r.ReadByte()] };
			for (int k = 0; k < d.Rings.Length; k++)
				d.Rings[k] = (r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
			d.S = new Stroke[r.ReadUInt16()];
			for (int k = 0; k < d.S.Length; k++)
			{
				float w = r.ReadByte() / 200f;
				int c = r.ReadUInt16();
				var s = new Stroke { w = w, x = new float[c], y = new float[c] };
				for (int q = 0; q < c; q++)
				{
					s.x[q] = r.ReadUInt16() / 65535f;
					s.y[q] = r.ReadUInt16() / 65535f;
				}
				d.S[k] = s;
			}
			all[name] = d;
		}
		return all;
	}

	/// <summary>Sheet the pen draws on: only how dark every dot is.</summary>
	private class Leaf
	{
		public readonly int W, H;
		public readonly float[] A;
		public Leaf(int w, int h) { W = w; H = h; A = new float[w * h]; }

		/// <summary>A short straight piece with round ends. Lines that cross do not make a dark knot.</summary>
		public void Dab(float x0, float y0, float x1, float y1, float r0, float r1, float a)
		{
			float m = Math.Max(r0, r1) + 1, dx = x1 - x0, dy = y1 - y0, l = dx * dx + dy * dy;
			int ax = Math.Max(0, (int)(Math.Min(x0, x1) - m)), bx = Math.Min(W - 1, (int)(Math.Max(x0, x1) + m) + 1), ay = Math.Max(0, (int)(Math.Min(y0, y1) - m)), by = Math.Min(H - 1, (int)(Math.Max(y0, y1) + m) + 1);
			for (int y = ay; y <= by; y++)
				for (int x = ax; x <= bx; x++)
				{
					float px = x + .5f - x0, py = y + .5f - y0, t = l < 1e-6f ? 0 : Math.Clamp((px * dx + py * dy) / l, 0, 1);
					float ex = px - dx * t, ey = py - dy * t, c = r0 + (r1 - r0) * t + .5f - MathF.Sqrt(ex * ex + ey * ey);
					if (c <= 0)
						continue;
					// thinner than a dot means paler, not narrower
					c = Math.Min(1, Math.Min(c, 2 * (r0 + (r1 - r0) * t))) * a;
					ref float at = ref A[y * W + x];
					if (c > at)
						at = c;
				}
		}
	}

	private static float Noise(float t, int seed)
	{
		int i = (int)MathF.Floor(t);
		float f = t - i;
		f = f * f * (3 - 2 * f);
		static float V(int n, int s)
		{
			uint h = unchecked((uint)(n * 374761393 + s * 668265263));
			h = unchecked((h ^ (h >> 13)) * 1274126177);
			return ((h ^ (h >> 16)) & 0xffff) / 32767.5f - 1;
		}
		return V(i, seed) * (1 - f) + V(i + 1, seed) * f;
	}

	/// <summary>Leads the pen through the points (in dots of the sheet).</summary>
	/// <param name="k">Dots in one unit of the page.</param>
	/// <param name="shake">How far the hand goes astray, in units.</param>
	/// <param name="skips">May the pen lose the paper for a moment.</param>
	private static void Lead(Leaf leaf, float[] x, float[] y, float k, float w, float a, int seed, float shake, bool skips = false, float taper = .5f)
	{
		float total = 0;
		for (int i = 1; i < x.Length; i++)
			total += MathF.Sqrt((x[i] - x[i - 1]) * (x[i] - x[i - 1]) + (y[i] - y[i - 1]) * (y[i] - y[i - 1]));
		if (total < .5f)
			return;
		float step = Math.Max(1.6f, 2.2f * k), at = 0, lx = 0, ly = 0, lr = 0;
		bool first = true;
		for (int i = 1; i < x.Length; i++)
		{
			float dx = x[i] - x[i - 1], dy = y[i] - y[i - 1], seg = MathF.Sqrt(dx * dx + dy * dy);
			int n = Math.Max(1, (int)MathF.Ceiling(seg / step));
			for (int q = first ? 0 : 1; q <= n; q++)
			{
				float f = q / (float)n, d = at + seg * f, u = d / k;
				float px = x[i - 1] + dx * f + Noise(u * .045f, seed) * shake * k + Noise(u * .19f, seed + 3) * shake * .28f * k;
				float py = y[i - 1] + dy * f + Noise(u * .045f + 40, seed + 1) * shake * k + Noise(u * .19f + 40, seed + 4) * shake * .28f * k;
				float end = Math.Min(d, total - d) / k, press = Math.Min(1, taper + end / 11f) * (1 + .24f * Noise(u * .035f, seed + 7));
				float r = Math.Max(.18f, w * k * press / 2);
				if (!first && !(skips && end > 14 && Noise(u * .05f, seed + 11) > .80f))
					leaf.Dab(lx, ly, px, py, lr, r, a);
				(lx, ly, lr, first) = (px, py, r, false);
			}
			at += seg;
		}
	}

	private static float Len(float[] x, float[] y)
	{
		float t = 0;
		for (int i = 1; i < x.Length; i++)
			t += MathF.Sqrt((x[i] - x[i - 1]) * (x[i] - x[i - 1]) + (y[i] - y[i - 1]) * (y[i] - y[i - 1]));
		return t;
	}

	/// <summary>Draws the thing.</summary>
	/// <param name="w">Size in units of the page, the sheet is larger by the pad on every side.</param>
	/// <param name="k">Dots in one unit.</param>
	/// <param name="rough">0: only the thing itself, 1: with all traces of work around it.</param>
	/// <returns>Darkness of every dot, 0 to 255, and the size of the sheet.</returns>
	public static (byte[] a, int w, int h) Draw(Drawn d, float w, float h, float k, bool flip, int seed, float rough, float pen = 1.25f, float turn = 0)
	{
		float cos = MathF.Cos(turn), sin = MathF.Sin(turn), bw = w * Math.Abs(cos) + h * Math.Abs(sin), bh = w * Math.Abs(sin) + h * Math.Abs(cos);
		int W = (int)MathF.Ceiling((bw + Pad * 2) * k), H = (int)MathF.Ceiling((bh + Pad * 2) * k);
		var leaf = new Leaf(W, H);
		var r = new Random(seed * 7919 + 13);
		float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
		(float x, float y) At(float u, float v)
		{
			float x = ((flip ? 1 - u : u) - .5f) * w, y = (v - .5f) * h;
			return ((Pad + bw / 2 + x * cos - y * sin) * k, (Pad + bh / 2 + x * sin + y * cos) * k);
		}
		float big = Math.Max(w, h), calm = Math.Clamp(big / 150, .45f, 1);
		if (rough > 0)
			Traces(leaf, d, bw, bh, h, k, flip, seed, rough, pen, r, At, turn);
		// a rich drawing made small loses its smallest strokes, or it would turn into a dark spot
		float least = 3.2f + Math.Clamp((d.S.Length - 45) / (big / 9), 0, 7);
		int id = 0;
		foreach (var s in d.S)
		{
			id++;
			float[] x = new float[s.x.Length], y = new float[s.x.Length];
			for (int i = 0; i < x.Length; i++)
				(x[i], y[i]) = At(s.x[i], s.y[i]);
			float len = Len(x, y) / k;
			// what is smaller than a grain of sand only makes dirt
			if (len < least)
				continue;
			// details step back in a small drawing
			float line = pen * (s.w > 1.5f ? s.w : s.w > .95f ? 1 : s.w > .8f ? .86f : .76f) * (big < 90 ? .92f : 1);
			Lead(leaf, x, y, k, line, s.w > .95f ? .92f : .80f, seed * 31 + id, .55f * calm, len > 60);
			// the hand looks for the outline: here and there it goes the same way once more
			if (rough > 0 && s.w > .8f && len > 34 && R(0, 1) < .30f + .34f * rough)
				Again(leaf, x, y, k, pen, seed * 17 + id, R(.22f, .62f), R(0, 1), R(1.1f, 2.6f) * calm * (r.Next(2) == 0 ? -1 : 1), R(.26f, .44f));
		}
		var o = new byte[W * H];
		for (int i = 0; i < o.Length; i++)
			o[i] = (byte)(leaf.A[i] * 255 + .5f);
		return (o, W, H);
	}

	/// <summary>A part of a stroke drawn once more, a little beside it and a little too far.</summary>
	private static void Again(Leaf leaf, float[] x, float[] y, float k, float pen, int seed, float part, float from, float off, float a)
	{
		int n = x.Length;
		if (n < 3)
			return;
		int c = Math.Max(3, (int)(n * part)), i0 = (int)((n - c) * from);
		var px = new List<float>();
		var py = new List<float>();
		for (int i = i0; i < Math.Min(n, i0 + c); i++)
		{
			int p = Math.Max(0, i - 1), q = Math.Min(n - 1, i + 1);
			float dx = x[q] - x[p], dy = y[q] - y[p], l = MathF.Max(.01f, MathF.Sqrt(dx * dx + dy * dy)), t = (i - i0) / (float)c, side = off * (.55f + .9f * t) * k;
			px.Add(x[i] - dy / l * side);
			py.Add(y[i] + dx / l * side);
		}
		// the hand is already moving before the pen comes down, and still moving when it goes up
		void Over(int e, int b, bool front)
		{
			float dx = px[e] - px[b], dy = py[e] - py[b], l = MathF.Max(.01f, MathF.Sqrt(dx * dx + dy * dy)), far = (5 + Math.Abs(Noise(seed, e + 2)) * 11) * k;
			float nx = px[e] + dx / l * far, ny = py[e] + dy / l * far;
			if (front) { px.Insert(0, nx); py.Insert(0, ny); } else { px.Add(nx); py.Add(ny); }
		}
		Over(0, Math.Min(2, px.Count - 1), true);
		Over(px.Count - 1, Math.Max(0, px.Count - 3), false);
		Lead(leaf, px.ToArray(), py.ToArray(), k, pen * .74f, a, seed, .95f, false, .2f);
	}

	/// <summary>What stays on the paper from the work: circles of the masses, the axis, the ground, a measure, a few strokes of shade.</summary>
	private static void Traces(Leaf leaf, Drawn d, float w, float h, float real, float k, bool flip, int seed, float rough, float pen, Random r, Func<float, float, (float x, float y)> At, float turn)
	{
		float R(float a, float b) => a + (b - a) * (float)r.NextDouble();
		float big = Math.Max(w, h), cx = (Pad + w / 2) * k, cy = (Pad + h / 2) * k;
		int left = big < 80 ? 1 : big < 150 ? 2 : 3, id = 100;
		if (rough < .6f)
			left--;
		// a measure is rare, masses and the axis are what a hand really starts with
		foreach (int kind in new[] { 0, 1, 2, 3, 4 }.OrderBy(q => r.NextDouble() + (q == 3 ? .55 : q == 4 ? .15 : 0)))
		{
			if (left <= 0)
				return;
			id += 20;
			switch (kind)
			{
				case 0 when d.Rings.Length > 0:
					foreach (var (rx, ry, rr) in d.Rings)
					{
						var (mx, my) = At(rx, ry);
						float size = rr * real * k * R(.96f, 1.12f), sq = R(.90f, 1.08f), t0 = R(0, 6.28f), turns = R(1.05f, 1.75f);
						int n = 44;
						float[] x = new float[n], y = new float[n];
						for (int i = 0; i < n; i++)
						{
							float t = t0 + i / (n - 1f) * turns * MathF.Tau, g = size * (1 + .05f * (i / (float)n - .5f));
							x[i] = mx + MathF.Cos(t) * g * sq;
							y[i] = my + MathF.Sin(t) * g / sq;
						}
						Lead(leaf, x, y, k, pen * .66f, R(.17f, .25f), seed + id++, 1.1f, false, .2f);
					}
					break;
				case 1:
				{
					// the axis goes through the whole thing and out of it on both sides
					float a = (flip ? -d.Axis : d.Axis) + turn + R(-.05f, .05f), c = MathF.Cos(a), s = MathF.Sin(a), half = Math.Min(Math.Abs(w / 2 / Math.Max(.01f, Math.Abs(c))), Math.Abs(h / 2 / Math.Max(.01f, Math.Abs(s)))) + R(6, Pad - 2);
					Lead(leaf, new[] { cx - c * half * k, cx, cx + c * half * k }, new[] { cy - s * half * k, cy, cy + s * half * k }, k, pen * .62f, R(.18f, .27f), seed + id++, .8f, false, .2f);
					if (r.Next(2) == 0)
					{
						float at = R(-.25f, .25f), q = Math.Min(w, h) * R(.30f, .52f), ox = cx + c * at * half * k, oy = cy + s * at * half * k;
						Lead(leaf, new[] { ox + s * q * k, ox - s * q * k }, new[] { oy - c * q * k, oy + c * q * k }, k, pen * .62f, R(.16f, .24f), seed + id++, .8f, false, .2f);
					}
					break;
				}
				case 2:
				{
					// the ground it stands on, a bit too long
					float y = (Pad + h + R(-1, 3)) * k, x0 = (Pad - R(2, 13)) * k, x1 = (Pad + w * R(.55f, 1) + R(0, 12)) * k;
					Lead(leaf, new[] { x0, (x0 + x1) / 2, x1 }, new[] { y, y + R(-1.5f, 1.5f) * k, y + R(-2, 2) * k }, k, pen * .72f, R(.30f, .44f), seed + id++, .9f, false, .2f);
					if (r.Next(2) == 0)
						Lead(leaf, new[] { x0 + R(8, 30) * k, x1 - R(0, w * .3f) * k }, new[] { y + R(3, 5) * k, y + R(3, 6) * k }, k, pen * .66f, R(.22f, .34f), seed + id++, .9f, false, .2f);
					break;
				}
				case 3:
				{
					// a measure beside it, with a tick at both ends
					bool up = h > w;
					float o = (up ? r.Next(2) == 0 ? Pad - R(8, 12) : Pad + w + R(8, 12) : Pad - R(8, 12)) * k, from = (Pad + (up ? h : w) * R(0, .12f)) * k, to = (Pad + (up ? h : w) * R(.82f, 1)) * k, tick = R(3, 5) * k;
					void L(float a0, float b0, float a1, float b1) => Lead(leaf, up ? new[] { b0, b1 } : new[] { a0, a1 }, up ? new[] { a0, a1 } : new[] { b0, b1 }, k, pen * .66f, .34f, seed + id++, .5f, false, .3f);
					L(from, o, to, o + R(-1.5f, 1.5f) * k);
					L(from, o - tick, from, o + tick);
					L(to, o - tick, to + R(-1, 1) * k, o + tick);
					break;
				}
				case 4:
				{
					// quick shade beside the lower edge
					int n = r.Next(5, 10);
					bool right = r.Next(2) == 0;
					float gap = R(3.2f, 4.6f), bx = right ? Pad + w * R(.58f, .74f) : Pad + w * R(.10f, .24f), by = Pad + h * R(.93f, 1.01f), l = Math.Min(h * .18f, R(11, 20));
					for (int i = 0; i < n; i++)
					{
						float q = l * (.6f + .5f * MathF.Sin((i + .5f) / n * MathF.PI)), x = bx + i * gap;
						Lead(leaf, new[] { (x + q * .5f) * k, (x - q * .15f) * k }, new[] { (by - q * .5f) * k, (by + q * .5f) * k }, k, pen * .66f, R(.30f, .42f), seed + id++, .5f, false, .25f);
					}
					break;
				}
				default:
					continue;
			}
			left--;
		}
	}
}
