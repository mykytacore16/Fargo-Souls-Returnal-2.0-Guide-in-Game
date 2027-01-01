using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>The way through the game: what has to be done, what is worth doing and what is only for those who want it.</summary>
internal class RoadMap
{
	public class Event
	{
		/// <summary>free: nobody needs it, good: worth doing once, soul: gives parts of the Soul of Eternity, must: the game does not go on without it or gets too hard.</summary>
		public string need, under;
		public string[] why, when, fargo;
		public Dictionary<string, string[][]> wep = new();
		public string[][] help = Array.Empty<string[]>();
	}
	/// <summary>Things of one place, what they are made into, and the soul or the force that needs it.</summary>
	public class Piece { public string[] it; public string up, soul; }
	public class Step { public string k, need, ru, en; public string Text => FargoGuide.Russian ? ru : en; }

	public Dictionary<string, Event> events = new();
	public Step[] road = Array.Empty<Step>();
	public Dictionary<string, Piece[]> soul = new();

	/// <summary>The road does not tell about bosses that the contents still keep secret.</summary>
	public static bool Seen(Step s)
	{
		int c = GuideData.Chapters.FindIndex(q => q.k == s.k);
		return c >= 0 && (GuideConfig.Instance.ShowAllChapters || (c < GuideData.Bosses ? c < Progress.Top() + 2 : Progress.Unlocked(c)));
	}

	private static RoadMap all = new();
	public static void Load(Mod mod) => all = mod.FileExists("Assets/events.json") ? JsonSerializer.Deserialize<RoadMap>(mod.GetFileBytes("Assets/events.json"), new JsonSerializerOptions { IncludeFields = true }) : new();

	public static Event Of(string k) => all.events.GetValueOrDefault(k);
	public static Step[] Steps => all.road;
	public static Piece[] Pieces(string k) => all.soul.GetValueOrDefault(k) ?? Array.Empty<Piece>();
	/// <summary>What this place gives for the souls. A long list is told by what is made of it.</summary>
	public static List<int> Short(string k)
	{
		var l = Pieces(k);
		var items = l.SelectMany(p => p.it).Select(GuideData.Item).Where(t => t > 0).Distinct().ToList();
		return items.Count <= 9 ? items : l.Select(p => GuideData.Item(p.up)).Where(t => t > 0).Distinct().ToList();
	}
	public static string Need(string k) => Of(k)?.need ?? all.road.FirstOrDefault(s => s.k == k)?.need;
	public static Color Paint(string need) => need switch { "must" => Book.Red, "soul" => new Color(122, 56, 168), "goal" => new Color(150, 100, 0), "good" => new Color(176, 104, 16), _ => Book.Teal };
	public static string Word(string need) => FargoGuide.T("Need_" + need);
}

/// <summary>A rubber stamp, a little crooked and not inked evenly: needed, worth it, or only if you like.</summary>
internal class Stamp : Block
{
	private readonly string text, need;
	private readonly float s;
	private readonly int seed;
	public Stamp(string need, float s, int seed)
	{
		this.need = need;
		this.s = s;
		this.seed = seed;
		text = RoadMap.Word(need).ToUpper();
		W = Book.Width(text, s, true) + 26 * s / .4f;
		H = 50 * s + 12;
		Tilt = -.05f - seed % 5 * .008f;
	}
	public override void Draw(float x, float y)
	{
		var c = RoadMap.Paint(need);
		float pad = 13 * s / .4f;
		Book.Blot(x + 3, y + 2, W - 6, H - 4, seed, .10f);
		Book.Text(text, x + pad, y + 5, s, c * .9f, true);
		Book.Frame(x, y, W, H, c * .85f, 2.3f, seed);
		Book.Frame(x + 4, y + 4, W - 8, H - 8, c * .5f, 1.1f, seed + 2);
	}
}

/// <summary>The aim of the whole mod: the Soul of Eternity, what it is made of and how much of that has already been in the bags.</summary>
internal class GrandAim : Block
{
	private readonly int type, had, all;
	private readonly List<string> text;
	private readonly string count;
	private const float Box = 84, S = .92f, L = 21.5f;
	public override IEnumerable<int> Things => new[] { type };
	public GrandAim(float w)
	{
		W = w;
		type = GuideData.Item("FargowiltasSouls/EternitySoul");
		text = Fit(FargoGuide.T("AimText"), w - Box - 22, S);
		var l = GuideData.Chapters.Where(c => c.get != null).SelectMany(c => c.get).SelectMany(p => p.l).Select(q => GuideData.Item(q.i)).Where(t => t > 0).Distinct().ToList();
		all = l.Count;
		had = l.Count(Collected.Had);
		count = FargoGuide.T("AimCount", had, all);
		H = Math.Max(Box + 10, 26 + text.Count * L + 44);
	}
	public override void Draw(float x, float y)
	{
		Book.Blot(x - 4, y - 2, Box + 18, Box + 16, 5, .44f);
		Book.Ring(x + 1, y + 3, Box + 6, Box + 6, Book.Accent, 2, 5, 1.2f);
		Book.Thing(type, x + 12, y + 14, Box - 16, Box - 16);
		float tx = x + Box + 22, bw = W - Box - 26, ty = y + 26 + text.Count * L + 6;
		Book.Text(FargoGuide.T("Aim"), tx, y - 1, 1.02f, RoadMap.Paint("goal"));
		Text(text, tx, y + 25, S, L, Book.Ink);
		// a bar filled with strokes of the pen
		var c = RoadMap.Paint("soul");
		Book.Frame(tx, ty, bw, 13, Book.Ink * .8f, 1.4f, 7);
		float full = bw * had / Math.Max(1, all);
		for (float q = 5; q < full - 1; q += 5)
			Book.Line(new[] { new Vector2(tx + q, ty + 11.5f), new Vector2(tx + Math.Min(q + 5, full), ty + 2) }, c, 1.7f, (int)q, .2f);
		Book.Text(count, tx, ty + 15, .80f, c);
	}
}

/// <summary>Things that a soul needs from here: their pictures, an arrow, and what they are made into.</summary>
internal class Relic : Block
{
	private readonly List<int> it;
	private readonly int up, c, seed;
	private readonly List<string> name, use;
	private readonly string soul, farm;
	private readonly float box, s;
	private readonly int lesson;
	private readonly float fs;
	private const float NS = .94f, L = 21.6f, US = .84f, UL = 19;
	public override IEnumerable<int> Things => it.Append(up);
	public Relic(RoadMap.Piece p, int seed, float w)
	{
		this.seed = seed;
		it = p.it.Select(GuideData.Item).Where(t => t > 0).ToList();
		up = GuideData.Item(p.up);
		c = GuideData.Chapters.FindIndex(q => q.k == p.soul);
		soul = GuideData.Chapters[c].Name;
		box = Math.Min(44, (w - 34) / (it.Count + 1) - 3);
		bool straight = GuideData.Item(GuideData.Chapters[c].item) == up;
		// many things of one set are named by what they make
		name = Fit(it.Count < 3 || straight ? string.Join(", ", it.Select(Lang.GetItemNameValue)) : Lang.GetItemNameValue(up), w, NS);
		use = straight || it.Count > 2 ? new() : Fit(FargoGuide.T("For", Lang.GetItemNameValue(up)), w, US);
		s = Math.Min(US, US * w / Math.Max(1, Book.Width(soul, US)));
		W = w;
		// a rare thing: how to get it without waiting for months
		if (it.Select(Farms.Of).FirstOrDefault(q => q != null) is { } rare && Farms.Named(rare.farm) is { } place)
			(farm, lesson) = (FargoGuide.T("FarmHere") + ": " + Lesson.In(place.name), place.lesson);
		fs = farm == null ? 0 : Math.Min(.80f, .80f * w / Math.Max(1, Book.Width(farm, .80f)));
		H = box + 5 + name.Count * L + use.Count * UL + UL + 8 + (farm != null ? 19 : 0);
		Tilt = Lean(seed, .010f);
	}
	public override void Draw(float x, float y)
	{
		if (seed % 3 == 0)
			Book.Blot(x - 4, y - 3, it.Count * (box + 3) + 6, box + 6, seed, .28f);
		for (int i = 0; i < it.Count; i++)
			Book.Thing(it[i], x + i * (box + 3), y, box, box);
		float ax = x + it.Count * (box + 3) + 1;
		Book.Arrow(ax, y + box * .56f, ax + 26, y + box * .52f, seed % 2 == 0 ? .26f : -.26f, Book.Accent, 1.9f, seed);
		Book.Thing(up, ax + 31, y, box, box);
		y += box + 5;
		Text(name, x, y - 1, NS, L, Book.Accent);
		y += name.Count * L;
		Text(use, x, y, US, UL, Book.Ink);
		y += use.Count * UL;
		var ink = RoadMap.Paint("soul");
		float sw = Book.Width(soul, s);
		bool on = Book.In(x - 2, y - 1, sw + 4, UL + 1);
		Book.Text(soul, x, y, s, on ? Book.Red : ink);
		Book.Under(x, y + UL - 2, sw, (on ? Book.Red : ink) * .7f, on ? 1.8f : 1.1f, seed);
		if (on)
			Book.LeadTo(c, soul);
		if (farm == null)
			return;
		y += UL + 1;
		sw = Book.Width(farm, fs);
		on = Book.In(x - 2, y - 1, sw + 4, UL);
		Book.Text(farm, x, y, fs, on ? Book.Red : Book.Green);
		Book.Under(x, y + UL - 3, sw, (on ? Book.Red : Book.Green) * .7f, on ? 1.8f : 1.1f, seed + 1);
		if (on)
			Book.LeadTo(Farms.Chapter, farm, lesson);
	}
}

/// <summary>What one of the stamps means.</summary>
internal class Meaning : Block
{
	private readonly Stamp stamp;
	private readonly List<string> text;
	public Meaning(string need, int seed, float w)
	{
		W = w;
		stamp = new Stamp(need, .42f, seed + 2);
		text = Fit(FargoGuide.T("Means_" + need), w, .96f);
		H = stamp.H + 12 + text.Count * 22.5f;
	}
	public override void Draw(float x, float y)
	{
		(float th, Vector2 pv) = (Book.Th, Book.Pivot);
		Book.Th = stamp.Tilt;
		Book.Pivot = new Vector2(x + stamp.W / 2 + 4, y + stamp.H / 2 + 2);
		stamp.Draw(x + 4, y + 2);
		(Book.Th, Book.Pivot) = (th, pv);
		Text(text, x, y + stamp.H + 12, .96f, 22.5f, Book.Ink);
	}
}

/// <summary>Is the event worth it: the stamp, why, and when is the best time.</summary>
internal class Verdict : Block
{
	private readonly Stamp stamp;
	private readonly List<string> why, when;
	private const float S = .94f, L = 22;
	public Verdict(RoadMap.Event e, int seed, float w)
	{
		W = w;
		stamp = new Stamp(e.need, .40f, seed);
		why = Fit(Lesson.In(e.why), w, S);
		when = Fit(Lesson.In(e.when), w, S);
		H = stamp.H + 12 + why.Count * L + 7 + when.Count * L + 3;
	}
	public override void Draw(float x, float y)
	{
		(float th, Vector2 pv) = (Book.Th, Book.Pivot);
		Book.Th = stamp.Tilt;
		Book.Pivot = new Vector2(x + stamp.W / 2 + 4, y + stamp.H / 2 + 2);
		stamp.Draw(x + 4, y + 2);
		(Book.Th, Book.Pivot) = (th, pv);
		y += stamp.H + 12;
		Text(why, x, y, S, L, Book.Ink);
		Text(when, x, y + why.Count * L + 7, S, L, Book.Accent);
	}
}

/// <summary>A thing that helps here and the reason in a few words.</summary>
internal class Advice : Block
{
	private readonly int type, seed;
	private readonly List<string> name, note;
	private const float S = .94f, L = 21.8f, NS = .84f, NL = 19, High = 46;
	private readonly float Box;
	public override IEnumerable<int> Things => new[] { type };
	public Advice(int type, string note, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		Box = Book.Wide(type, High, w > 230 ? 1.75f : 1.35f);
		name = Fit(Lang.GetItemNameValue(type), w - Box - 9, S);
		this.note = Fit(note, w - Box - 9, NS);
		W = w;
		H = Math.Max(High, name.Count * L + this.note.Count * NL + 2) + 5;
		Tilt = Lean(seed, .012f);
	}
	public override void Draw(float x, float y)
	{
		Book.Thing(type, x, y, Box, High);
		float tw = name.Max(q => Book.Width(q, S));
		bool on = Book.In(x + Box + 7, y - 1, tw + 4, name.Count * L);
		Text(name, x + Box + 9, y, S, L, on ? Book.Red : Book.Accent);
		Book.Under(x + Box + 9, y + name.Count * L - 3, Book.Width(name[^1], S), (on ? Book.Red : Book.Accent) * .7f, on ? 1.9f : 1.1f, seed);
		Text(note, x + Box + 9, y + name.Count * L + 2, NS, NL, Book.Ink);
		if (on)
			Book.Lead(type, Lang.GetItemNameValue(type));
	}
}

/// <summary>A step of the way: the boss or the event, whether it is needed, and what it gives.</summary>
internal class Milestone : Block
{
	private readonly RoadMap.Step step;
	private readonly int c, seed;
	private readonly List<string> text;
	private readonly string name, word;
	private const float S = .98f, NS = .85f, NL = 19.2f, WS = .72f;
	private readonly float box, s;
	private readonly int per;
	public int Chapter => c;
	public bool Side => step.need != "must";
	/// <param name="full">With the pictures of the things that the souls need from there.</param>
	public Milestone(RoadMap.Step step, int seed, float w, bool full = true)
	{
		this.step = step;
		this.seed = seed;
		c = GuideData.Chapters.FindIndex(q => q.k == step.k);
		box = Side ? 38 : 46;
		name = GuideData.Chapters[c].Name;
		word = RoadMap.Word(step.need);
		float room = w - box - 10;
		s = Math.Min(S, S * room / Math.Max(1, Book.Width(name, S)));
		text = Fit(step.Text, room, NS);
		W = w;
		// the word stands beside the name when there is place for it
		Below = Book.Width(name, s) + Book.Width(word, WS) + 20 > room;
		parts = step.need == "goal" || !full ? new() : RoadMap.Short(step.k);
		per = Math.Max(1, (int)(room / (Bit + 4)));
		H = Math.Max(box, 23 + (Below ? 17 : 0) + text.Count * NL + (parts.Count + per - 1) / per * (Bit + 3)) + 6;
	}
	private readonly bool Below;
	private readonly List<int> parts;
	private const float Bit = 27;
	public override IEnumerable<int> Things => parts;
	public override void Draw(float x, float y)
	{
		float ty = y + 23 + (Below ? 17 : 0), py = ty + text.Count * NL + 2;
		// the small pictures have pages of their own
		bool open = Progress.Unlocked(c), on = open && Book.In(x - 2, y - 2, W + 2, parts.Count > 0 ? py - y : H);
		for (int i = 0; i < parts.Count; i++)
			Book.Thing(parts[i], x + box + 9 + i % per * (Bit + 4), py + i / per * (Bit + 3), Bit, Bit);
		Book.Icon(c, x + box / 2, y + box / 2, box);
		if (GuideData.Chapters[c].ev < 2 && Progress.Done(GuideData.Chapters[c]))
			Book.Over(() => Book.Medal("Done", x + box - 5, y + box - 6, Color.White));
		float tx = x + box + 10, nw = Book.Width(name, s);
		Book.Text(name, tx, y - 1, s, on ? Book.Red : Side ? Book.Accent : Book.Ink);
		if (on)
			Book.Under(tx, y + 21, nw, Book.Red, 1.8f, seed);
		var p = RoadMap.Paint(step.need);
		float wx = Below ? tx : tx + nw + 12, wy = Below ? y + 22 : y + 4, ww = Book.Width(word, WS);
		Book.Text(word, wx, wy, WS, p);
		if (step.need != "free")
			Book.Under(wx, wy + 16, ww, p * .8f, 1.2f, seed * 3 + 1);
		Text(text, tx, ty, NS, NL, Book.Ink);
		if (on)
			Book.LeadTo(c, name);
	}
}

/// <summary>A piece of the way on one page: a dashed path that winds from one picture to the next, as on an old map.</summary>
internal class Route : Block
{
	private readonly List<(Milestone m, float x, float y)> l = new();
	private readonly int seed;
	private readonly bool goesOn;
	/// <param name="taken">How many of the steps found a place here.</param>
	public Route(IReadOnlyList<RoadMap.Step> steps, int from, float w, float tall, out int taken)
	{
		seed = from + 3;
		W = w;
		float y = 0;
		int i = from;
		for (; i < steps.Count; i++)
		{
			float shift = 20 + 20 * MathF.Sin(i * 1.15f) + (steps[i].need != "must" ? 26 : 0);
			var m = new Milestone(steps[i], i, w - shift);
			if (y + m.H > tall)
				break;
			l.Add((m, shift, y));
			y += m.H + 6 + i % 3 * 2;
		}
		taken = i - from;
		goesOn = i < steps.Count;
		H = y;
	}
	public override void Draw(float x, float y)
	{
		var c = Book.Accent * .75f;
		for (int i = 0; i < l.Count; i++)
		{
			var (m, mx, my) = l[i];
			float r = m.Side ? 19 : 23;
			Vector2 a = new(x + mx + r, y + my + r * 2 + 3);
			if (i == l.Count - 1 && !goesOn)
				break;
			Vector2 b = i + 1 < l.Count ? new(x + l[i + 1].x + (l[i + 1].m.Side ? 19 : 23), y + l[i + 1].y - 4) : new(a.X - 6, Math.Min(a.Y + 26, y + Page.Height + 6));
			float len = Vector2.Distance(a, b);
			if (len < 8)
				continue;
			Vector2 mid = (a + b) / 2 + new Vector2(i % 2 == 0 ? 9 : -9, 0);
			int n = Math.Max(2, (int)(len / 9));
			for (int q = 0; q < n; q++)
			{
				Vector2 At(float t) => (1 - t) * (1 - t) * a + 2 * t * (1 - t) * mid + t * t * b;
				Book.Line(new[] { At((q + .1f) / n), At((q + .68f) / n) }, c, 2f, seed + q, .3f);
			}
		}
		foreach (var (m, mx, my) in l)
			m.Draw(x + mx, y + my);
	}
}

internal static partial class Lore
{
	/// <summary>Page with the whole way through the game.</summary>
	public const int Road = Index + 900;
}

internal static partial class Pages
{
	/// <summary>The whole way from the first tree to the last boss.</summary>
	public static List<Page> WholeRoad()
	{
		Start("contents");
		dense = false;
		New(0);
		var h = new Heading(FargoGuide.T("Road"), .66f, 9);
		Put(h, 14, 0);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 8;
		last = Vector2.Zero;
		Place(w => new GrandAim(w), 424);
		Place(w => new TextBlock(FargoGuide.T("RoadText"), .88f, Book.Ink, w), 424);
		float top = last.Y + pages[^1].Blocks[^1].b.H + 14;
		var steps = RoadMap.Steps.Where(s => s.k is not ("eater" or "brain") || (s.k == "brain") == WorldGen.crimson).Where(s => GuideData.Chapters.Any(c => c.k == s.k)).ToList();
		int whole = steps.Count;
		steps = steps.Where(RoadMap.Seen).ToList();
		// the aim at the end of the road is shown only when the whole road is
		if (steps.Count < whole)
			steps.RemoveAll(s => s.need == "goal");
		for (int i = 0; i < steps.Count;)
		{
			var r = new Route(steps, i, 424, Page.Height - top - 4, out int taken);
			if (taken > 0)
			{
				Put(r, 6, top);
				sheet.Mark(0, top, Page.Width, r.H + 4);
				i += taken;
			}
			if (i < steps.Count)
				New(0);
			top = 6;
		}
		if (steps.Count < whole)
		{
			floor = Math.Max(floor, pages[^1].Blocks[^1].y + pages[^1].Blocks[^1].b.H);
			Place(w => new TextBlock(FargoGuide.T("RoadMore"), .92f, Book.Faded, w), 380, 424);
		}
		if (pages.Count % 2 == 1)
		{
			// at the beginning the road is short: the other page tells what the words mean
			New(0);
			var words = new Heading(FargoGuide.T("RoadWords"), .50f, 4);
			Put(words, 20, 4);
			float at = words.H + 22;
			int n = 0;
			foreach (string need in new[] { "must", "soul", "good", "free" })
			{
				var st = new Meaning(need, n, 380);
				Put(st, 14 + n % 2 * 34, at);
				at += st.H + 12;
				n++;
			}
			sheet.Mark(0, 0, Page.Width, at);
		}
		return End();
	}

	/// <summary>What comes after this boss: everything up to the next one that has to be beaten.</summary>
	private static void Onwards(string k)
	{
		int at = Array.FindIndex(RoadMap.Steps, s => s.k == k);
		if (at < 0)
			return;
		var next = new List<RoadMap.Step>();
		// the others of the same tier that still live come first, and nothing follows the mechanical bosses until all three are beaten
		var others = RoadMap.Steps.Where(s => s.k != k && Progress.Tier(k).Contains(s.k) && !Progress.Done(GuideData.Chapters.Find(c => c.k == s.k))).ToList();
		bool hold = others.Any(s => s.need == "must");
		next.AddRange(others.Where(s => hold || Array.IndexOf(RoadMap.Steps, s) < at));
		foreach (var s in RoadMap.Steps.Skip(hold ? RoadMap.Steps.Length : at + 1))
		{
			if (s.k is "eater" or "brain" && (s.k == "brain") != WorldGen.crimson || !RoadMap.Seen(s))
				continue;
			// four things that are up to you at most, the rest is in the plan; then the fight that cannot be skipped
			if (s.need == "must" || next.Count < 4)
				next.Add(s);
			if (s.need == "must")
				break;
		}
		if (next.Count == 0)
			return;
		int seed = rng.Next(1000);
		Block All(float w) => new Pile(next.Select((s, i) => (Block)new Milestone(s, seed + i, w, next.Count < 4)).Append(new Further(global::FargoGuide.Lore.Road, -1, FargoGuide.T("Road"), null, seed, w)), 6);
		Head("WhatNext", All, 300, 340, 390, 424);
		// bosses of other mods that fit in here, a way beside the way
		var tier = Progress.Tier(k);
		if (GuideData.Chapters.FindIndex(c => c.k == k) >= GuideData.Bosses || tier.Length > 0 && k != tier[^1] || k is "hm")
			return;
		var side = Branches.After(Armory.Step(k)).Take(4).ToList();
		for (int i = 0; i < side.Count; i++)
		{
			int n = i, sd = note++;
			Block Make(float w) => new SideBoss(side[n], sd, w);
			if (i == 0)
				Head("BranchHere", true, Make, new[] { 240f, 280, 330 });
			else
				Place(Make, 240, 280, 330);
		}
	}

	/// <summary>Everything from this boss or event that the Soul of Eternity needs.</summary>
	private static void ForSoul(string k)
	{
		var l = RoadMap.Pieces(k);
		if (l.Length == 0)
			return;
		int seed = note;
		note += l.Length;
		// two by two, so that the list may go on to the next page
		for (int n = 0; n < l.Length; n += 2)
		{
			var some = l.Skip(n).Take(2).ToList();
			int from = seed + n;
			Block Make(float w) => some.Count == 1 ? new Relic(some[0], from, w) : new Grid(some.Select((p, i) => (Func<float, Block>)(z => new Relic(p, from + i, z))), w);
			var widths = some.Count == 1 ? new[] { 206f, 230, 260 } : new[] { 424f };
			if (n == 0)
				Head("ForSoul", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("ForSoulText"), .86f, Book.Faded, w), Make(w) }, 7), some.Count == 1 ? new[] { 236f, 270, 310 } : widths);
			else
				Place(Make, widths);
		}
	}

	/// <summary>Weapons for an event: by classes, or only those of the chosen one.</summary>
	private static void Armed(RoadMap.Event e, string cls)
	{
		static List<(int t, string s)> Real(string[][] l) => (l ?? Array.Empty<string[]>()).Select(q => (GuideData.Item(q[0]), q[FargoGuide.Russian ? 1 : 2])).Where(q => q.Item1 > 0 && q.Item1 != (WorldGen.crimson ? ItemID.Vilethorn : ItemID.CrimsonRod)).ToList();
		var by = new[] { "melee", "ranged", "magic", "summon" }.Where(k => cls == null || cls == k).Select(k => (k, l: Real(e.wep.GetValueOrDefault(k)))).Where(q => q.l.Count > 0).ToList();
		// the first tab tells about the event itself, weapons stand on the tabs of the classes
		if (cls == null)
			by.Clear();
		bool first = true;
		foreach (var (k, l) in by)
		{
			int seed = note;
			note += 6;
			Block Part(float w) => new Titled(new Heading(FargoGuide.T("Class" + k), .37f, seed, 236), new Grid(l.Select((q, i) => (Func<float, Block>)(z => new Advice(q.t, q.s, seed + i, z))), w), seed);
			if (first)
				Head("EvWeapons", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("EvWeaponsText"), .88f, Book.Faded, w), Part(w) }, 6), 300, 424);
			else
				Place(Part, 206, 230, 424);
			first = false;
		}
		var help = Real(e.help);
		if (help.Count > 0 && cls == null)
		{
			int seed = note;
			note += 6;
			Head("EvHelp", w => new Grid(help.Select((q, i) => (Func<float, Block>)(z => new Advice(q.t, q.s, seed + i, z))), w), 212, 240, 424);
		}
	}
}
