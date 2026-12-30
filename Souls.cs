using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>The Soul itself, large, with what it does.</summary>
internal class SoulHead : Block
{
	private readonly int type, seed;
	private readonly List<string> text;
	private const float S = .94f, L = 22, Box = 96;
	public SoulHead(int type, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		W = w;
		text = Fit(Info.Effect(type), W - Box - 26, S);
		H = Math.Max(Box + 12, text.Count * L + 10);
	}
	public override void Draw(float x, float y)
	{
		Book.Blot(x - 4, y - 4, Box + 20, Box + 18, seed, .44f);
		Book.Ring(x + 1, y + 1, Box + 8, Box + 8, Book.Accent, 2, seed, 1.2f);
		Book.Thing(type, x + 11, y + 11, Box - 12, Box - 12);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], x + Box + 26, y + Math.Max(2, (Box - text.Count * L) / 2) + i * L, S, Book.Ink);
	}
}

/// <summary>One part of a Soul and what that part is made of. A part that has pages of its own leads there.</summary>
internal class Branch : Block
{
	private readonly Part p;
	private readonly int type, seed, link = -1;
	private readonly List<string> name, note;
	private readonly List<(int t, int n)> kids = new();
	private const float Box = 48, NS = .94f, TS = .80f, Kid = 34;
	private readonly float nl = NS * 22, tl = TS * 22.5f;
	private int Per => Math.Max(1, (int)((W - Box - 20) / (Kid + 9)));
	private int Rows => (kids.Count + Per - 1) / Per;

	public override IEnumerable<int> Things => kids.Select(q => q.t).Prepend(type);

	public Branch(Part p, int seed, float w)
	{
		this.p = p;
		this.seed = seed;
		W = w;
		type = GuideData.Item(p.i);
		if (p.link != null)
			link = GuideData.Chapters.FindIndex(c => c.k == p.link);
		foreach (var q in p.kids ?? new())
			if (GuideData.Item(q.i) is > 0 and var t)
				kids.Add((t, q.n));
		name = Fit(Lang.GetItemNameValue(type) + (p.n > 1 ? " ×" + p.n : ""), W - Box - 12, NS);
		note = Fit(link >= 0 ? FargoGuide.T("OwnPages") : kids.Count > 0 ? "" : Info.Short(GuideData.Source(type)), W - Box - 12, TS);
		H = Math.Max(Box + 4, name.Count * nl + 4 + note.Count * tl + Rows * (Kid + 6)) + 6;
		Tilt = Lean(seed, .012f);
	}

	public override void Draw(float x, float y)
	{
		if (seed % 3 == 0)
			Book.Blot(x - 5, y - 4, Box + 10, Box + 8, seed, .30f);
		Book.Thing(type, x, y, Box, Box, p.n);
		float tx = x + Box + 12;
		Text(name, tx, y - 1, NS, nl, Book.Accent);
		Book.Under(tx, y + name.Count * nl - 1, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.4f, seed);
		float ty = y + name.Count * nl + 4;
		bool on = link >= 0 && Book.In(tx, ty - 1, Book.Width(note[0], TS) + 4, tl + 2);
		Text(note, tx, ty, TS, tl, on ? Book.Red : link >= 0 ? Book.Teal : Book.Faded);
		if (on)
		{
			Book.Under(tx, ty + tl - 2, Book.Width(note[0], TS), Book.Red, 1.3f, seed);
			if (Book.Clicked())
				Book.Jump(link);
		}
		ty += note.Count * tl;
		for (int i = 0; i < kids.Count; i++)
		{
			float kx = tx + 8 + i % Per * (Kid + 9), ky = ty + i / Per * (Kid + 6) + 1;
			Book.Thing(kids[i].t, kx, ky, Kid, Kid, kids[i].n);
			if (i % Per > 0)
				Book.Text("+", kx - 9, ky + 8, .72f, Book.Accent * .8f);
		}
	}
}

/// <summary>Raw things that have to be got by hand: what, how many and exactly where. Things with the same story share one note.</summary>
internal class Gain : Block
{
	private readonly List<(int type, int n)> l;
	private readonly int seed, per;
	private readonly bool many;
	private readonly List<(string s, int i)> name = new();
	private readonly List<string> how;
	private const float Box = 40, Step = 46, NS = .88f, TS = .80f;
	private readonly float nl = NS * 22, tl = TS * 22.5f;
	private int Rows => (l.Count + per - 1) / per;
	public override IEnumerable<int> Things => l.Select(q => q.type);
	private readonly string place;
	private static Color Ink(string k) => k switch { "boss" => Book.Red, "mob" => new Color(150, 78, 30), "shop" => new Color(140, 104, 12), "fish" => new Color(26, 92, 150), "chest" => new Color(120, 70, 30), "event" => new Color(120, 48, 150), "craft" => Book.Teal, _ => Book.Green };

	public Gain(List<Need> all, string place, int seed, float w)
	{
		this.place = place;
		this.seed = seed;
		W = w;
		l = all.Select(q => (GuideData.Item(q.i), q.n)).ToList();
		// two or three pictures stand under each other beside the words, more of them lie in even rows above the words
		many = l.Count > 3;
		per = many ? Math.Max(1, (int)((W + Step - Box) / Step)) : 1;
		if (many)
			per = (int)Math.Ceiling(l.Count / Math.Ceiling(l.Count / (float)per));
		float tw = many ? W : W - Box - 8;
		string Name(int i) => Lang.GetItemNameValue(l[i].type) + (l[i].n > 1 ? " ×" + l[i].n : "");
		if (many)
			name.AddRange(Fit(string.Join(", ", Enumerable.Range(0, l.Count).Select(Name)), tw, NS).Select(s => (s, -1)));
		else
			for (int i = 0; i < l.Count; i++)
				name.AddRange(Fit(Name(i), tw, NS).Select(s => (s, i)));
		how = Fit(Sources.Named(l.Select(q => q.type), Lesson.In(all[0].t)), tw, TS);
		float words = name.Count * nl + 2 + how.Count * tl;
		H = (many ? 19 + Rows * Step + words : Math.Max(l.Count * Step - 4, 17 + words)) + 4;
		Tilt = Lean(seed, .012f);
	}
	public override void Draw(float x, float y)
	{
		float tx = many ? x : x + Box + 8;
		for (int i = 0; i < l.Count; i++)
			Book.Thing(l[i].type, x + i % per * Step, y + (many ? 19 : 4) + i / per * Step, Box, Box);
		// where to go, in a word
		string s = FargoGuide.T("Place_" + place);
		Book.Text(s, tx + 1, y - 1, .70f, Ink(place));
		Book.Under(tx + 1, y + 14, Book.Width(s, .70f), Ink(place), 1.1f, seed / 3 * 3 + 1);
		y += many ? 19 + Rows * Step : 17;
		for (int i = 0; i < name.Count; i++)
			Book.Text(name[i].s, tx, y - 1 + i * nl, NS, name[i].i >= 0 && l[name[i].i] is var q && Collected.State(q.type) == Got.Now && Book.Owned(q.type) >= q.n ? Book.Green : Book.Accent);
		for (int i = 0; i < how.Count; i++)
			Book.Text(how[i], tx + (i * 5 + seed) % 3, y + name.Count * nl + 2 + i * tl, TS, Book.Ink);
	}
}

internal static partial class Pages
{
	/// <summary>A Soul or a Force: first the tree of its parts, then everything that has to be got, sorted by the place where it is.</summary>
	private static List<Page> Soul(Chapter c)
	{
		// only what belongs to the parts of the soul may be drawn here
		theme0 = new();
		scrawl = "k_acc";
		supply = 0;
		dense = true;
		New(0);
		int type = GuideData.Item(c.item);
		var title = new Heading(c.Name, .70f, rng.Next(1000));
		Put(title, R(-4, 10), R(0, 5));
		sheet.Mark(0, 0, title.W + 10, title.H + 4);
		floor = title.H + 4;
		Place(w => new SoulHead(type, 4, w), 430);
		if (GuideData.Recipes(type).FirstOrDefault() is { } r && r.requiredTile.FirstOrDefault(-1) is >= 0 and var tile)
			Place(w => new TextBlock(FargoGuide.T("Station", Station(tile)), .88f, Book.Faded, w), 300, 430);
		Batch(c.tree.Select(p => { int seed = note++; return (Func<float, Block>)(w => new Branch(p, seed, w)); }), "Tree", false, new[] { 206f, 214, 236, 268, 310 });
		var parts = c.get.SelectMany(p => p.l).Select(q => GuideData.Item(q.i)).Where(t => t > 0).ToList();
		about = parts.ToHashSet();
		// the bosses that carry the parts stand beside them while there is room, the others after everything else
		var lairs = parts.Where(t => Origin.Of(t)?.k == "boss").SelectMany(t => Origin.Of(t).b ?? Array.Empty<string>()).GroupBy(k => k).OrderByDescending(g => g.Count()).Select(g => GuideData.Chapters.FindIndex(q => q.k == g.Key)).Where(n => n >= 0 && Progress.Unlocked(n)).Take(6)
			.Select(b => { int seed = note++; return Once(w => new Lair(b, w, seed)); }).Where(b => !Tuck(b, new[] { 180f, 204 })).ToList();
		FargoShares(type, "FargoParts");
		Gather(c);
		foreach (var b in lairs)
			Place(b, 180, 204);
		// where a boss is called has already been said beside him
		var views = parts.Where(t => Origin.Of(t)?.k != "boss" && Found(t) is { } p && Wild.View(p) != null).DistinctBy(Found).Take(8).ToList();
		// two by two, so that they can be shared between the last pages
		dense = false;
		for (int n = 0; n < views.Count; n += 2)
		{
			var some = views.Skip(n).Take(2).ToList();
			int seed = note;
			note += 2;
			Block Make(float w) => new Grid(some.Select((t, z) => (Func<float, Block>)(q => new Photo(Found(t), 0, q, seed + z, t))), w);
			var widths = some.Count > 1 ? new[] { 424f } : new[] { 206f, 224 };
			if (n == 0)
				Head("WhereParts", Make, widths);
			else
				Place(Make, widths);
		}
		Round(parts.Prepend(type).ToList(), Next("@g_gear", "modes", "modifiers"));
		return End();
	}
}
