using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;

namespace FargoGuide;

/// <summary>The first spread of the book: the whole way from the start to the Soul of Eternity as a line over both pages. What lies far ahead is only a question mark.</summary>
internal class WayMap : Block
{
	/// <summary>From the left page to the right one, the fold lies between them.</summary>
	private const float Shift = 480, Fold = 460, Step = 6;
	private static readonly Vector2[] anchors =
	{
		new(24, 116), new(120, 94), new(228, 120), new(334, 96), new(410, 142), new(396, 226), new(298, 250), new(192, 228), new(92, 252), new(28, 304), new(48, 372), new(144, 392), new(250, 368), new(346, 394), new(424, 380),
		new(504, 392), new(600, 408), new(716, 384), new(826, 404), new(896, 352), new(878, 276), new(780, 250), new(672, 274), new(572, 250), new(508, 206), new(526, 134), new(616, 110), new(700, 126), new(752, 104),
	};
	private static readonly Vector2 end = new(844, 78);
	/// <summary>The same way in five rows a page instead of three: for the many bosses of big mods.</summary>
	private static readonly Vector2[] winding = Winding();
	private static readonly Vector2[][] lines = new Vector2[2][];
	private readonly Vector2[] line;

	private static Vector2[] Winding()
	{
		var l = new List<Vector2>();
		var r = new Random(5);
		for (int page = 0; page < 2; page++)
			for (int row = 0; row < 5; row++)
			{
				float y = page == 0 ? 106 + row * 71 : 390 - row * 71, x0 = page == 0 ? 30 : 510, x1 = page == 1 && row == 4 ? 742 : x0 + 384;
				for (int i = 0; i < 5; i++)
				{
					float k = i / 4f;
					l.Add(new(row % 2 == 0 ? x0 + (x1 - x0) * k : x1 - (x1 - x0) * k, y + (i is 0 or 4 ? 0 : r.Next(-8, 9))));
				}
			}
		return l.ToArray();
	}

	private readonly record struct Point(int C, string Need, Vector2 At, float Along, bool Known, bool Done);
	private readonly int half;
	private readonly List<Point> points = new();
	/// <summary>A boss of another mod on the same way, right after the last boss of Fargo that comes before him.</summary>
	private readonly record struct Guest(Branches.Stop S, Vector2 At, int From, int N, int Of);
	private readonly List<Guest> guests = new();
	/// <summary>The more stand on the way, the smaller they get.</summary>
	private readonly float f, small;
	private const float Less = .78f;

	/// <summary>The places of all side ways, found once for a set of mods.</summary>
	private class Plan { public float Size; public Dictionary<int, Vector2[]> At = new(); }
	private static Plan plan;
	private static string planned;

	/// <summary>Distance between two neighbours and the place on the line. The fold is jumped over, on both sides of it the points stand at equal distances.</summary>
	private static (float unit, Func<float, float> place) Rhythm(Vector2[] line, float weight)
	{
		int a = Array.FindIndex(line, line.Length / 3, p => p.X > Fold - 38), b = Array.FindIndex(line, a, p => p.X > Fold + 42);
		float whole = (line.Length - 1) * Step, jump = (b - a) * Step;
		return ((whole - jump) / Math.Max(1, weight), at => at > a * Step ? at + jump : at);
	}

	/// <summary>
	/// Looks for free paper beside the main way for every group of bosses. Large groups choose first; when there is no room for all of them, everybody gets smaller.
	/// Null when even small ones do not fit.
	/// </summary>
	private static Plan Loops(int count, Dictionary<int, int> groups)
	{
		var way = lines[0] ??= Smooth(anchors);
		var (unit, place) = Rhythm(way, count - 1);
		Vector2 On(int i) => i == count - 1 ? end : way[Math.Clamp((int)MathF.Round(place(unit * i) / Step), 0, way.Length - 1)];
		var main = Enumerable.Range(0, count).Select(On).ToArray();
		var thin = way.Where((_, i) => i % 2 == 0).ToArray();
		foreach (float size in new[] { 1f, .9f, .8f, .7f, .6f })
		{
			var p = new Plan { Size = size };
			var taken = new List<Vector2>();
			var used = new List<(Vector2, Vector2)>();
			bool all = true;
			foreach (var (from, n) in groups.OrderByDescending(q => q.Value).ThenBy(q => q.Key))
			{
				Vector2 a = main[from], b = main[from + 1], mid = (a + b) / 2, t = Vector2.Normalize(b - a);
				// over the fold there is no paper: the loop stays on the page where it begins
				if (a.X < Fold != b.X < Fold)
					(mid, t) = (a + new Vector2(-20, 0), new Vector2(1, 0));
				float top = float.MaxValue;
				Vector2[] best = null;
				foreach (var (l, extra) in Shapes(mid, t, n, 42 * size))
				{
					float cost = extra;
					for (int i = 0; i < n && cost < top; i++)
						cost += Trouble(l[i], a.X < Fold, size, main, thin, taken);
					cost += (Vector2.Distance(a, l[0]) + Vector2.Distance(l[^1], b)) * .6f;
					if (cost >= top)
						continue;
					// neither the main way nor another loop may be crossed, and nobody stands on the line
					cost += Cross(a, l[0], from, main, taken, size) + Cross(l[^1], b, from, main, taken, size);
					var mine = Enumerable.Range(0, n + 1).Select(i => (i == 0 ? a : l[i - 1], i == n ? b : l[i])).ToList();
					foreach (var (p0, p1) in mine)
					{
						cost += 300 * used.Count(u => Meet(p0, p1, u.Item1, u.Item2));
						for (int m = 0; m + 1 < count; m++)
							if (m != from && Meet(p0, p1, main[m], main[m + 1]))
								cost += 300;
					}
					if (cost < top)
						(top, best) = (cost, l);
				}
				if (top > 520)
				{
					all = false;
					break;
				}
				p.At[from] = best;
				for (int i = 0; i <= n; i++)
					used.Add((i == 0 ? a : best[i - 1], i == n ? b : best[i]));
				taken.AddRange(best);
			}
			if (all)
				return p;
		}
		return null;
	}

	/// <summary>All forms a side way may have: a row that runs along, or a loop that goes out on one side and comes back on the other, the last one at its tip.</summary>
	private static IEnumerable<(Vector2[] l, float extra)> Shapes(Vector2 mid, Vector2 t, int n, float gap)
	{
		var ways = new[] { t, new Vector2(t.X < 0 ? -1 : 1, 0), new Vector2(0, t.Y < 0 ? -1 : 1) };
		foreach (var d in ways)
			foreach (float side in new[] { 1f, -1 })
			{
				var o = new Vector2(-d.Y, d.X) * side;
				float askew = d == t ? 0 : 8;
				for (float far = 42; far <= 108; far += 6)
					for (float shift = -96; shift <= 96; shift += 12)
					{
						float extra = askew + Math.Abs(shift) * .5f + Math.Abs(far - 54) * .4f;
						if (n < 5)
							yield return (Enumerable.Range(0, n).Select(i => mid + d * ((i - (n - 1) / 2f) * gap + shift) + o * (far + (n > 2 ? 12 * MathF.Sin(MathF.PI * i / (n - 1)) : 0))).ToArray(), extra);
						if (n < 3)
							continue;
						// out and back
						int half = n / 2;
						float wide = gap * (n % 2 == 0 ? 1.02f : 1.12f);
						var l = new Vector2[n];
						for (int i = 0; i < half; i++)
						{
							l[i] = mid + d * (shift - wide / 2) + o * (far + i * gap);
							l[n - 1 - i] = mid + d * (shift + wide / 2) + o * (far + i * gap);
						}
						if (n % 2 == 1)
							l[half] = mid + d * shift + o * (far + (half - .2f) * gap);
						yield return (l, extra + (n < 5 ? 10 : 0));
					}
			}
	}

	private static bool Meet(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
	{
		static float Turn(Vector2 p, Vector2 q, Vector2 r) => (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
		if (a == c || a == d || b == c || b == d)
			return false;
		return Turn(a, b, c) * Turn(a, b, d) < 0 && Turn(c, d, a) * Turn(c, d, b) < 0;
	}

	private static float Trouble(Vector2 q, bool first, float size, Vector2[] main, Vector2[] way, List<Vector2> taken)
	{
		float r = 17 * size, x0 = first ? 0 : Shift;
		if (q.X < x0 + r - 4 || q.X > x0 + Page.Width - r + 4 || q.Y > 416 || q.Y < 40 || q.X < 262 && q.Y < 62 + r)
			return 1000;
		foreach (var m in main)
			if (Vector2.DistanceSquared(m, q) is var d && d < (m == end ? (66 + r) * (66 + r) : (22 + r) * (22 + r)))
				return 1000;
		foreach (var m in taken)
			if (Vector2.DistanceSquared(m, q) < 4.2f * r * r)
				return 1000;
		float near = way.Min(w => Vector2.DistanceSquared(w, q));
		return near < (r + 5) * (r + 5) ? 1000 : 0;
	}

	private static float Cross(Vector2 a, Vector2 b, int from, Vector2[] main, List<Vector2> taken, float size)
	{
		float cost = 0;
		for (int i = 1; i < 8; i++)
		{
			var q = Vector2.Lerp(a, b, i / 8f);
			for (int m = 0; m < main.Length; m++)
				if (m != from && m != from + 1 && Vector2.DistanceSquared(main[m], q) < 20 * 20)
					cost += 120;
			foreach (var g in taken)
				if (Vector2.DistanceSquared(g, q) < 18 * 18 * size * size)
					cost += 120;
		}
		return cost + Math.Max(0, Vector2.Distance(a, b) - 70) * .5f;
	}
	private readonly int here;
	private readonly float walked;
	/// <summary>How many steps are behind and how many there are.</summary>
	public int Behind { get; }
	public int All { get; }
	/// <summary>The chapter that is next, or -1.</summary>
	public int Next { get; }

	public WayMap(int half)
	{
		this.half = half;
		(W, H) = (Page.Width, Page.Height);
		var steps = RoadMap.Steps.Where(s => !(s.k is "eater" or "brain" && s.k == "brain" != Terraria.WorldGen.crimson)).Select(s => (s, c: GuideData.Chapters.FindIndex(q => q.k == s.k))).Where(q => q.c >= 0).ToList();
		// bosses of other mods go their own way beside the main one: off from the boss they come after and back at the next one
		var after = Branches.All.Values.SelectMany(l => l).Where(s => s.E.Boss).OrderBy(s => s.E.At).GroupBy(s => Math.Clamp(steps.FindIndex(q => q.c == Branches.Anchor(s)), 0, steps.Count - 2)).ToDictionary(g => g.Key, g => g.ToList());
		string key = steps.Count + "|" + string.Join(",", after.OrderBy(q => q.Key).Select(q => q.Key + ":" + q.Value.Count));
		if (planned != key)
			(planned, plan) = (key, after.Count == 0 ? null : Loops(steps.Count, after.ToDictionary(q => q.Key, q => q.Value.Count)));
		bool inside = after.Count > 0 && plan == null;
		line = lines[inside ? 1 : 0] ??= Smooth(inside ? winding : anchors);
		// so many that no loop finds a place: then they stand on the main way itself, and it winds more
		float weight = steps.Count - 1 + (inside ? after.Values.Sum(l => l.Count) * Less : 0);
		var (unit, place) = Rhythm(line, weight);
		float gone = 0;
		f = inside ? Math.Clamp(Math.Min(unit / 56, .84f), .5f, 1) : 1;
		small = inside ? f : plan?.Size ?? 1;
		for (int i = 0; i < steps.Count; i++)
		{
			var (s, c) = steps[i];
			bool goal = s.need == "goal";
			float at = place(gone);
			gone += unit;
			if (after.TryGetValue(i, out var l))
				for (int n = 0; n < l.Count; n++)
				{
					gone -= inside ? (1 - Less) * unit : 0;
					guests.Add(new(l[n], inside ? Of(place(gone)) : plan.At[i][n], inside ? -1 : i, n, l.Count));
					gone += inside ? unit : 0;
				}
			points.Add(new(c, s.need, goal ? end : Of(at), at, goal || RoadMap.Seen(s), !goal && Progress.Done(GuideData.Chapters[c])));
		}
		// after the last boss that was beaten; what was left out before stays without a tick
		int past = points.FindLastIndex(p => p.Done && p.C < GuideData.Bosses);
		// a boss that cannot be skipped is never passed by: Plantera waits for all three mechanical ones
		int gate = points.FindIndex(p => p.C < GuideData.Bosses && p.Need == "must" && !p.Done);
		if (past >= 0 && Progress.Tier(GuideData.Chapters[points[past].C].k) is { Length: > 0 } tier)
			past = Math.Min(past, points.FindIndex(p => GuideData.Chapters[p.C].k == tier[0]));
		here = gate >= 0 && past > gate ? gate : points.FindIndex(Math.Max(0, past), p => p.Need is "must" or "soul" && !p.Done);
		walked = here < 0 ? (line.Length - 1) * Step : points[here].Along;
		All = points.Count(p => p.Need != "goal");
		Behind = points.Count(p => p.Done);
		Next = here < 0 ? -1 : points[here].C;
	}

	private Vector2 Of(float along) => line[Math.Clamp((int)MathF.Round(along / Step), 0, line.Length - 1)];
	private bool Mine(Vector2 p) => p.X < Fold == (half == 0);

	/// <summary>A smooth line through all anchors, in steps of the same length.</summary>
	private static Vector2[] Smooth(Vector2[] anchors)
	{
		var fine = new List<Vector2>();
		for (int i = 0; i < anchors.Length - 1; i++)
			for (int q = 0; q < 40; q++)
				fine.Add(Vector2.CatmullRom(anchors[Math.Max(0, i - 1)], anchors[i], anchors[i + 1], anchors[Math.Min(anchors.Length - 1, i + 2)], q / 40f));
		fine.Add(anchors[^1]);
		var even = new List<Vector2> { fine[0] };
		foreach (var p in fine)
			while (Vector2.Distance(even[^1], p) >= Step)
				even.Add(even[^1] + Vector2.Normalize(p - even[^1]) * Step);
		return even.ToArray();
	}

	public override void Occupy(Sheet s, float x, float y)
	{
		float dx = x - (half == 0 ? 0 : Shift);
		foreach (var p in line.Where(Mine))
			s.Mark(p.X + dx - 7, p.Y + y - 7, 14, 14);
		foreach (var p in points.Where(p => Mine(p.At)))
		{
			float r = p.Need == "goal" ? 62 : 25;
			s.Mark(p.At.X + dx - r, p.At.Y + y - r, r * 2, r * 2 + (p.C == Next ? 16 : 0));
		}
		foreach (var g in guests.Where(g => Mine(g.At)))
			s.Mark(g.At.X + dx - 22 * small, g.At.Y + y - 22 * small, 44 * small, 44 * small);
	}

	public override void Draw(float x, float y)
	{
		float dx = x - (half == 0 ? 0 : Shift);
		Vector2 At(Vector2 p) => new(p.X + dx, p.Y + y);
		// what is behind is one firm line, the rest is only pencilled in
		int last = (int)(walked / Step);
		var run = new List<Vector2>();
		void Stroke(Color c, float w, int seed)
		{
			if (run.Count > 1)
				Book.Line(run.ToArray(), c, w, seed, .5f);
			run.Clear();
		}
		for (int i = 0; i <= last && i < line.Length; i += 2)
		{
			if (Mine(line[i]))
				run.Add(At(line[i]));
			if (run.Count > 14 || !Mine(line[i]))
			{
				var tail = run.Count > 0 ? run[^1] : default;
				bool on = Mine(line[i]);
				Stroke(Book.Accent * .8f, 3f, i);
				if (on)
					run.Add(tail);
			}
		}
		Stroke(Book.Accent * .8f, 3f, last);
		for (int i = last + 2; i < line.Length - 1; i += 3)
			if (Mine(line[i]))
				Book.Line(new[] { At(line[i]), At(line[i + 1]), At(line[Math.Min(line.Length - 1, i + 2)]) }.Take(2).ToArray(), Book.Faded * .75f, 2f, i, .3f);

		// the mechanical bosses are one pack: a broad stroke of the marker lies under all three
		var pack = points.Where(p => p.Known && Progress.Tier(GuideData.Chapters[p.C].k) is { Length: > 0 } t && t[0] == "twins" && Mine(p.At)).ToList();
		if (pack.Count > 1)
		{
			var under = line.Skip((int)(pack[0].Along / Step) - 3).Take((int)((pack[^1].Along - pack[0].Along) / Step) + 7).Where(Mine).Select(At).ToArray();
			for (int i = 0; i + 4 < under.Length; i += 3)
				Book.Blot(under[i].X - 30, under[i].Y - 26, 60, 52, i, .16f);
			var mid = under[under.Length / 2];
			string any = FargoGuide.T("PackAny");
			float aw = Book.Width(any, .68f);
			Book.Text(any, Math.Clamp(mid.X - aw / 2, x + 2, x + Page.Width - aw - 2), mid.Y - 46 * f, .68f, Book.Accent);
		}
		for (int i = 0; i < guests.Count; i++)
			if (guests[i].From >= 0 && Mine(guests[i].At))
				Aside(i, At);
		for (int i = 0; i < guests.Count; i++)
			if (Mine(guests[i].At))
				Visit(guests[i].S, At(guests[i].At), i);
		for (int i = 0; i < points.Count; i++)
			if (Mine(points[i].At))
				Mark(points[i], At(points[i].At), i);
	}

	/// <summary>The side way: off from the main one, from boss to boss in one round line, and the last of them leads back.</summary>
	private void Aside(int i, Func<Vector2, Vector2> at)
	{
		var g = guests[i];
		if (g.N > 0)
			return;
		var to = points[g.From + 1];
		var l = new List<(Vector2 p, float r, bool done)> { (points[g.From].At, 20, true) };
		for (int k = 0; k < g.Of; k++)
			l.Add((guests[i + k].At, 18 * small, guests[i + k].S.E.Down));
		if (Mine(to.At))
			l.Add((to.At, to.Need == "goal" ? 60 : 20, to.Done));
		for (int k = 0; k + 1 < l.Count; k++)
		{
			Vector2 a = l[k].p, b = l[k + 1].p, before = k > 0 ? l[k - 1].p : a, next = k + 2 < l.Count ? l[k + 2].p : b;
			var run = new List<Vector2>();
			for (int q = 0; q <= 14; q++)
			{
				var w = Vector2.CatmullRom(before, a, b, next, q / 14f);
				if (Vector2.Distance(w, a) > l[k].r && Vector2.Distance(w, b) > l[k + 1].r)
					run.Add(at(w));
			}
			bool done = l[k + 1].done && l[k].done;
			if (run.Count > 1)
				Book.Line(run.ToArray(), done ? Book.Accent * .8f : Book.Teal * .6f, done ? 2.2f : 1.7f, i + k, .3f);
		}
	}

	/// <summary>A boss of another mod: a little smaller, with a thin ring of its own colour. A click opens his page.</summary>
	private void Visit(Branches.Stop s, Vector2 at, int seed)
	{
		bool hover = Book.In(at.X - 15 * small, at.Y - 15 * small, 30 * small, 30 * small);
		var c = hover ? Book.Red : Book.Teal * .7f;
		if (s.E.Step > Branches.Sight && !s.E.Down)
		{
			float r = 9 * small, z = .66f * small;
			Book.Ring(at.X - r, at.Y - r, r * 2, r * 2, c, 1.3f, seed, 1.08f);
			Book.Text("?", at.X - Book.Width("?", z) / 2, at.Y - 11.5f * z, z, c);
			if (hover)
				Book.HoverText = FargoGuide.T("WayUnknown");
			return;
		}
		Book.Ring(at.X - 15 * small, at.Y - 15 * small, 30 * small, 30 * small, c, hover ? 1.8f : 1.3f, seed, 1.08f);
		Branches.Face(s, at.X, at.Y, 25 * small);
		if (!s.E.Down && Skips.Is(s.E.Key))
			Book.Over(() => Book.Line(new[] { new Vector2(at.X - 12 * small, at.Y + 9 * small), new Vector2(at.X + 12 * small, at.Y - 9 * small) }, Book.Faded, 2.2f, seed, .4f));
		if (s.E.Down)
			Book.Over(() => Book.Medal("Done", at.X + 11 * small, at.Y + 10 * small, Color.White));
		if (!hover)
			return;
		string about = Branches.About(s) + "\n" + FargoGuide.T("GearMod", Branches.Title(s.E.Mod));
		if (Wild.Has(s.E.Npcs[0]))
			Book.Lead(-s.E.Npcs[0], about);
		else
			Book.HoverText = about;
	}

	private void Mark(Point p, Vector2 at, int seed)
	{
		var ch = GuideData.Chapters[p.C];
		if (p.Need == "goal")
		{
			bool on = Book.In(at.X - 52, at.Y - 50, 104, 100);
			Book.Blot(at.X - 74, at.Y - 62, 148, 124, seed, .46f);
			Book.Ring(at.X - 56, at.Y - 54, 112, 108, on ? Book.Red : RoadMap.Paint("goal"), 2.6f, seed, 1.9f);
			Book.Icon(p.C, at.X, at.Y, 88);
			if (on)
				Book.LeadTo(p.C, ch.Name);
			return;
		}
		bool side = p.Need is "good" or "free", hover = Book.In(at.X - 19 * f, at.Y - 19 * f, 38 * f, 38 * f);
		if (!p.Known)
		{
			float r = (side ? 10 : 13) * f;
			Book.Ring(at.X - r, at.Y - r, r * 2, r * 2, (hover ? Book.Red : Book.Faded) * .8f, 1.6f, seed, 1.08f);
			float s = (side ? .72f : .92f) * f;
			Book.Text("?", at.X - Book.Width("?", s) / 2, at.Y - 11.5f * s, s, hover ? Book.Red : Book.Faded);
			if (hover)
				Book.HoverText = FargoGuide.T("WayUnknown");
			return;
		}
		if (seed % 2 == 0 || p.C == Next)
			Book.Blot(at.X - 27 * f, at.Y - 24 * f, 54 * f, 48 * f, seed, p.C == Next ? .5f : .26f);
		if (p.C == Next)
		{
			Book.Ring(at.X - 26 * f, at.Y - 25 * f, 52 * f, 50 * f, Book.Red, 2.4f, seed, 1.9f);
			string s = FargoGuide.T("WayHere");
			// a side way may begin right below: then the words stand above
			bool under = guests.Any(g => Math.Abs(g.At.X - p.At.X) < 70 && g.At.Y - p.At.Y is > 0 and < 84);
			Book.Text(s, at.X - Book.Width(s, .82f) / 2, under ? at.Y - 47 * f : at.Y + 25 * f, .82f, Book.Red);
		}
		else if (hover)
			Book.Ring(at.X - 23 * f, at.Y - 22 * f, 46 * f, 44 * f, Book.Red, 1.8f, seed, 1.12f);
		Book.Icon(p.C, at.X, at.Y, (side ? 27 : 35) * f);
		if (!p.Done && side && Skips.Is(ch.k))
			Book.Over(() => Book.Line(new[] { new Vector2(at.X - 13, at.Y + 10), new Vector2(at.X + 13, at.Y - 10) }, Book.Faded, 2.4f, seed, .4f));
		if (p.Done)
			Book.Over(() => Book.Medal("Done", at.X + 13 * f, at.Y + 12 * f, Color.White));
		else if (p.C != Next && Hints.Why(p.C) != null)
			Book.Over(() => Book.Medal("Hint", at.X + 17 * f, at.Y - 13 * f, Color.White));
		if (hover)
			Book.LeadTo(p.C, ch.Name + "\n" + RoadMap.Word(p.Need));
	}
}

/// <summary>How far the player has come, and the next step with a link.</summary>
internal class WayCount : Block
{
	private readonly WayMap map;
	public WayCount(WayMap map, float w) { this.map = map; W = w; H = 52; }
	public override void Draw(float x, float y)
	{
		Book.Text(FargoGuide.T("WayCount", map.Behind, map.All), x, y, .98f, Book.Ink);
		if (map.Next < 0)
			return;
		string to = FargoGuide.T("WayNext"), name = GuideData.Chapters[map.Next].Name;
		if (Progress.Tier(GuideData.Chapters[map.Next].k) is { Length: > 0 } tier && tier[0] == "twins")
			name += FargoGuide.T("PackLeft", tier.Count(k => !Progress.Done(GuideData.Chapters.Find(c => c.k == k))));
		float a = Book.Width(to, .98f) + 8, s = Math.Min(.98f, .98f * (W - a) / Book.Width(name, .98f)), w = Book.Width(name, s);
		bool on = Book.In(x + a - 2, y + 24, w + 4, 25);
		Book.Text(to, x, y + 25, .98f, Book.Ink);
		Book.Text(name, x + a, y + 25, s, on ? Book.Red : Book.Accent);
		Book.Under(x + a, y + 47, w, (on ? Book.Red : Book.Accent) * .7f, on ? 1.9f : 1.2f, 3);
		if (on)
			Book.LeadTo(map.Next, name);
	}
}
