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
	private static Vector2[] line;

	private readonly record struct Point(int C, string Need, Vector2 At, float Along, bool Known, bool Done);
	private readonly int half;
	private readonly List<Point> points = new();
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
		line ??= Smooth();
		var steps = RoadMap.Steps.Where(s => !(s.k is "eater" or "brain" && s.k == "brain" != Terraria.WorldGen.crimson)).Select(s => (s, c: GuideData.Chapters.FindIndex(q => q.k == s.k))).Where(q => q.c >= 0).ToList();
		// the fold is jumped over, on both sides of it the points stand at equal distances
		int a = Array.FindIndex(line, line.Length / 3, p => p.X > Fold - 38), b = Array.FindIndex(line, a, p => p.X > Fold + 42);
		float whole = (line.Length - 1) * Step, jump = (b - a) * Step;
		for (int i = 0; i < steps.Count; i++)
		{
			var (s, c) = steps[i];
			bool goal = s.need == "goal";
			float at = (whole - jump) * i / Math.Max(1, steps.Count - 1);
			if (at > a * Step)
				at += jump;
			points.Add(new(c, s.need, goal ? end : Of(at), at, goal || RoadMap.Seen(s), !goal && Progress.Done(GuideData.Chapters[c])));
		}
		// after the last boss that was beaten; what was left out before stays without a tick
		int past = points.FindLastIndex(p => p.Done && p.C < GuideData.Bosses);
		// a boss that cannot be skipped is never passed by: Plantera waits for all three mechanical ones
		int gate = points.FindIndex(p => p.C < GuideData.Bosses && p.Need == "must" && !p.Done);
		if (past >= 0 && Progress.Tier(GuideData.Chapters[points[past].C].k) is { Length: > 0 } tier)
			past = Math.Min(past, points.FindIndex(p => GuideData.Chapters[p.C].k == tier[0]));
		here = gate >= 0 && past > gate ? gate : points.FindIndex(Math.Max(0, past), p => p.Need is "must" or "soul" && !p.Done);
		walked = here < 0 ? whole : points[here].Along;
		All = points.Count(p => p.Need != "goal");
		Behind = points.Count(p => p.Done);
		Next = here < 0 ? -1 : points[here].C;
	}

	private static Vector2 Of(float along) => line[Math.Clamp((int)MathF.Round(along / Step), 0, line.Length - 1)];
	private bool Mine(Vector2 p) => p.X < Fold == (half == 0);

	/// <summary>A smooth line through all anchors, in steps of the same length.</summary>
	private static Vector2[] Smooth()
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
			Book.Text(any, mid.X - Book.Width(any, .68f) / 2, mid.Y - 46, .68f, Book.Accent);
		}
		for (int i = 0; i < points.Count; i++)
			if (Mine(points[i].At))
				Mark(points[i], At(points[i].At), i);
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
		bool side = p.Need is "good" or "free", hover = Book.In(at.X - 19, at.Y - 19, 38, 38);
		if (!p.Known)
		{
			float r = side ? 10 : 13;
			Book.Ring(at.X - r, at.Y - r, r * 2, r * 2, (hover ? Book.Red : Book.Faded) * .8f, 1.6f, seed, 1.08f);
			float s = side ? .72f : .92f;
			Book.Text("?", at.X - Book.Width("?", s) / 2, at.Y - 11.5f * s, s, hover ? Book.Red : Book.Faded);
			if (hover)
				Book.HoverText = FargoGuide.T("WayUnknown");
			return;
		}
		if (seed % 2 == 0 || p.C == Next)
			Book.Blot(at.X - 27, at.Y - 24, 54, 48, seed, p.C == Next ? .5f : .26f);
		if (p.C == Next)
		{
			Book.Ring(at.X - 26, at.Y - 25, 52, 50, Book.Red, 2.4f, seed, 1.9f);
			string s = FargoGuide.T("WayHere");
			Book.Text(s, at.X - Book.Width(s, .82f) / 2, at.Y + 25, .82f, Book.Red);
		}
		else if (hover)
			Book.Ring(at.X - 23, at.Y - 22, 46, 44, Book.Red, 1.8f, seed, 1.12f);
		Book.Icon(p.C, at.X, at.Y, side ? 27 : 35);
		if (!p.Done && side && Skips.Is(ch.k))
			Book.Over(() => Book.Line(new[] { new Vector2(at.X - 13, at.Y + 10), new Vector2(at.X + 13, at.Y - 10) }, Book.Faded, 2.4f, seed, .4f));
		// bosses of other mods go off from here and come back at the next boss
		if (p.C < GuideData.Bosses && (Progress.Tier(ch.k) is { Length: 0 } || Progress.Tier(ch.k)[^1] == ch.k) && Branches.After(Armory.Step(ch.k)) is { Count: > 0 } off && ch.k != "hm")
		{
			var twig = new Vector2(at.X + 24, at.Y - 24);
			bool near = Book.In(twig.X - 9, twig.Y - 9, 20, 19);
			Book.Line(new[] { new Vector2(at.X + 11, at.Y - 12), new Vector2(at.X + 17, at.Y - 21), twig }, near ? Book.Red : Book.Accent * .8f, 1.6f, seed, .3f);
			Book.Text("+" + off.Count, twig.X - 5, twig.Y - 9, .62f, near ? Book.Red : Book.Accent);
			if (near)
			{
				Book.LeadWays(FargoGuide.T("BranchHere") + ": " + string.Join(", ", off.Take(5).Select(o => o.E.Step <= Branches.Sight ? o.E.Name : "?")));
				hover = false;
			}
		}
		if (p.Done)
			Book.Over(() => Book.Medal("Done", at.X + 13, at.Y + 12, Color.White));
		else if (p.C != Next && Hints.Why(p.C) != null)
			Book.Over(() => Book.Medal("Hint", at.X + 17, at.Y - 13, Color.White));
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
