using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>What can be made of Fargo's enchantments and accessories: how far the player has come, what lies in the bags and what is still missing.</summary>
internal static class Smithy
{
	/// <param name="Have">Share of the parts that are there, 1: everything.</param>
	internal record Make(int Type, Entry E, Recipe R, float Have)
	{
		public bool Ready => Have >= 1;
	}

	private static readonly string[] kinds = { "ench", "eternity", "acc", "force", "soul" };
	private static List<Entry> all;
	private static List<Entry> All => all ??= GuideData.Items.Where(e => kinds.Contains(e.c) && e.Type > 0 && GuideData.Recipes(e.Type).Count > 0 && ContentSamples.ItemsByType[e.Type].accessory).OrderBy(e => e.Stage).ThenBy(e => Array.IndexOf(kinds, e.c)).ToList();
	public static void Forget() => all = null;

	/// <summary>Is the fight behind the player that this stage waits for.</summary>
	public static bool Open(int stage)
	{
		if (stage <= 0)
			return true;
		string k = GuideData.Chapters[stage].k;
		bool Did(string q) => Progress.Done(GuideData.Chapters.Find(c => c.k == q));
		return k switch
		{
			"eater" or "brain" => Did("eater") || Did("brain"),
			// hallowed bars fall from each of the three, chlorophyte waits for all of them
			"twins" => Did("twins") || Did("destroyer") || Did("prime"),
			"prime" => Did("twins") && Did("destroyer") && Did("prime"),
			_ => Did(k)
		};
	}

	public static int Count(Recipe r, Item q) => GuideData.Variants(r, q.type).Sum(Book.Owned);

	public static Make Of(Entry e)
	{
		// of several recipes the one that is nearest to its end
		var best = GuideData.Recipes(e.Type).Select(r => (r, s: r.requiredItem.Count == 0 ? 0 : r.requiredItem.Average(q => Math.Min(1f, Count(r, q) / (float)Math.Max(1, q.stack))))).OrderByDescending(q => q.s).First();
		return new Make(e.Type, e, best.r, best.s);
	}

	public static List<Make> Now() => All.Where(e => Open(e.Stage)).Select(Of).ToList();
	/// <summary>The next step that brings something new, and how much.</summary>
	public static (int stage, List<Entry> l) Later()
	{
		var l = All.Where(e => !Open(e.Stage)).ToList();
		return l.Count == 0 ? (-1, l) : (l[0].Stage, l.Where(e => e.Stage == l[0].Stage).ToList());
	}

	/// <summary>Changes when something was made or found: then the pages have to be written anew.</summary>
	public static int Stamp()
	{
		var h = new HashCode();
		foreach (var m in Now())
		{
			h.Add(Collected.Had(m.Type));
			foreach (var q in m.R.requiredItem)
				h.Add(Math.Min(q.stack, Count(m.R, q)));
		}
		return h.ToHashCode();
	}

	// ---------- copies ----------
	private static System.Reflection.MethodInfo dupable;
	private static bool looked;
	/// <summary>Price of a copy at the Enchanted Tree in copper coins, 0 if the tree does not copy it. The tree itself is asked.</summary>
	public static int Copy(int type)
	{
		if (!looked)
		{
			looked = true;
			if (ModContent.TryFind("Fargowiltas/EnchantedTreeTileEntity", out ModTileEntity t))
				dupable = t.GetType().GetMethod("IsItemDupable", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public);
		}
		try { return dupable?.Invoke(null, new object[] { type }) is true ? ContentSamples.ItemsByType[type].value * 2 : 0; }
		catch { return 0; }
	}

	/// <summary>What of Fargo's things is made of it.</summary>
	public static List<int> Next(int type) => GuideData.AllUses(type).Where(t => t != type && GuideData.ByType.TryGetValue(t, out var e) && kinds.Contains(e.c)).OrderBy(t => GuideData.ByType[t].Stage).ToList();
}

/// <summary>One thing to make: what it does, what it takes, what is there already, what it is good for later and what a copy costs.</summary>
internal class CraftCard : Block
{
	private readonly Smithy.Make m;
	private readonly int seed, copy, per;
	private readonly bool wide;
	private readonly List<(int type, int need, int[] any)> parts;
	private readonly List<int> next;
	private readonly List<string> name, text, later, lack, place;
	private const float Box = 50, NS = .94f, TS = .84f, FS = .76f;
	private readonly float nl = NS * 22, tl = TS * 22.6f, fl = FS * 22.6f, head, step, cell, gap;
	public override IEnumerable<int> Things => parts.Select(p => p.type).Prepend(m.Type);

	public CraftCard(Smithy.Make m, int seed, float w, bool hint)
	{
		(this.m, this.seed, W) = (m, seed, w);
		wide = w > 300;
		copy = Smithy.Copy(m.Type);
		next = Smithy.Next(m.Type);
		parts = m.R.requiredItem.Select(q => (q.type, q.stack, GuideData.Variants(m.R, q.type).ToArray())).ToList();
		name = Fit(Lang.GetItemNameValue(m.Type), w - Box - 12, NS);
		text = Fit(Info.Effect(m.Type), wide ? w - Box - 12 : w, TS);
		int tile = m.R.requiredTile.FirstOrDefault(-1);
		// nearly all of them are made at the same tree, only the others need a word about the place
		place = tile < 0 || TileLoader.GetTile(tile)?.Name == "EnchantedTreeSheet" ? new() : Fit(FargoGuide.T("CraftAt", Stations.Name(tile)), w - 4, FS);
		later = next.Count == 0 ? new() : Fit(FargoGuide.T("CraftNext", string.Join(", ", next.Take(2).Select(Lang.GetItemNameValue))), w - 4, FS);
		// the part that stops the work, and where it is
		var miss = !hint || m.Ready ? default : parts.Where(p => p.any.Sum(Book.Owned) < p.need).Select(p => (p.type, s: From(p.type))).FirstOrDefault(p => !string.IsNullOrEmpty(p.s));
		lack = miss.type <= 0 ? new() : Fit(miss.s, w - 4, FS);
		head = Math.Max(Box, wide ? name.Count * nl + 5 + text.Count * tl : name.Count * nl + 5) + 5;
		// the parts of one recipe stand in one row, a long recipe gets two of them
		int row = parts.Count > 7 ? (parts.Count + 1) / 2 : parts.Count;
		gap = wide ? 14 : 7;
		cell = Math.Min(36, (w - (row - 1) * gap) / Math.Max(1, row));
		per = row;
		step = cell + (parts.Any(p => p.need > 1) ? 19 : 8);
		H = head + (wide ? 0 : text.Count * tl + 5) + (parts.Count + per - 1) / per * step + (place.Count + later.Count + lack.Count) * fl + (copy > 0 ? fl + 1 : 0) + 8;
		Tilt = Lean(seed, .010f);
	}

	/// <summary>In a few words where a part comes from: who drops it, who sells it, in which bag it lies, or what the book says about it.</summary>
	private string From(int type)
	{
		// what is made of ore and wood needs no words
		if (GuideData.Recipes(type).Count > 0)
			return null;
		string name = Lang.GetItemNameValue(type);
		int now = Armory.Level(m.Type);
		if (Sources.Drops(type).Where(q => !q.ev && Armory.Met(q.npc) <= now).ToList() is { Count: > 0 } d)
			return FargoGuide.T("CraftDrops", name, string.Join(", ", d.Select(q => Lang.GetNPCNameValue(q.npc)).Distinct().Take(2)), Pages.Pct(d[0].d.Rate));
		if (Sources.Shop(type) is > 0 and var npc)
			return FargoGuide.T("CraftSold", name, Lang.GetNPCNameValue(npc));
		// what lies in the bag of a boss
		if (GuideData.Chapters.Take(GuideData.Bosses).SelectMany(c => c.b).FirstOrDefault(b => b.Type > 0 && Progress.Loot(b.Type).Any(d => d.Type == type)) is { } boss)
			return FargoGuide.T("CraftBoss", name, boss.Name);
		return Info.Short(GuideData.Source(type)) is { Length: > 0 } s ? name + ": " + s : null;
	}

	public override void Draw(float x, float y)
	{
		if (m.Ready)
			Book.Blot(x - 5, y - 5, Box + 12, Box + 12, seed, .5f);
		else if (seed % 3 != 1)
			Book.Blot(x - 5, y - 4, Box + 10, Box + 8, seed, .26f);
		Book.Thing(m.Type, x, y, Box, Box);
		float tx = x + Box + 12, ty = wide ? y - 1 : y + Math.Max(0, (Box - name.Count * nl - 4) / 2);
		var tone = m.Ready ? Book.Green : Book.Accent;
		Text(name, tx, ty, NS, nl, tone);
		Book.Under(tx, ty + name.Count * nl - 1, name.Max(q => Book.Width(q, NS)), tone, 1.5f, seed);
		if (wide)
			Text(text, tx, ty + name.Count * nl + 5, TS, tl, Book.Ink);
		y += head;
		if (!wide)
		{
			Text(text, x, y, TS, tl, Book.Ink);
			y += text.Count * tl + 5;
		}
		for (int i = 0; i < parts.Count; i++)
		{
			var (type, need, any) = parts[i];
			float cx = x + i % per * (cell + gap), cy = y + i / per * step;
			int have = any.Sum(Book.Owned);
			Book.Thing(any.Length > 1 ? any.Prepend(type).Distinct().Take(6).ToArray() : new[] { type }, cx, cy, cell, cell, tick: false);
			if (i % per > 0 && gap > 10)
				Book.Text("+", cx - gap / 2 - 4, cy + cell / 2 - 9, .70f, Book.Accent * .8f);
			if (need > 1)
			{
				string s = have >= need ? need.ToString() : have + "/" + need;
				Book.Text(s, cx + cell / 2 - Book.Width(s, .68f) / 2, cy + cell - 1, .68f, have >= need ? Book.Green : Book.Faded);
			}
			else if (have > 0)
				Book.Over(() => Book.Medal("Done", cx + cell - 5, cy + 5, Color.White));
		}
		y += (parts.Count + per - 1) / per * step;
		Text(place, x, y, FS, fl, Book.Faded);
		y += place.Count * fl;
		Text(lack, x, y, FS, fl, Book.Teal);
		y += lack.Count * fl;
		Text(later, x, y, FS, fl, Book.Faded);
		y += later.Count * fl;
		if (copy > 0)
		{
			string s = FargoGuide.T("CraftCopy");
			Book.Text(s, x, y, FS, Book.Faded);
			Told.Purse(copy, x + Book.Width(s, FS) + 7 + Told.PurseWidth(copy, FS), y, FS, Book.Ink);
		}
	}
}

/// <summary>The same in one line, for things that could have been made long ago: the thing, its name and its parts.</summary>
internal class CraftRow : Block
{
	private readonly Smithy.Make m;
	private readonly List<string> name;
	private readonly List<(int type, int need, int[] any)> parts;
	private readonly int seed, per;
	private readonly float step;
	private const float Box = 38, Cell = 25, S = .84f, L = 18.6f;
	public override IEnumerable<int> Things => new[] { m.Type };
	public CraftRow(Smithy.Make m, int seed, float w)
	{
		(this.m, this.seed, W) = (m, seed, w);
		name = Fit(Lang.GetItemNameValue(m.Type), w - Box - 10, S);
		parts = m.R.requiredItem.Select(q => (q.type, q.stack, GuideData.Variants(m.R, q.type).ToArray())).ToList();
		per = 6;
		step = Math.Min(Cell + 4, (w - Box - 10 - Cell) / 5);
		H = Math.Max(Box, name.Count * L + (parts.Count + per - 1) / per * (Cell + 3)) + 6;
	}
	public override void Draw(float x, float y)
	{
		Book.Thing(m.Type, x, y + 2, Box, Box, tick: false);
		Text(name, x + Box + 10, y - 1, S, L, Book.Accent);
		float at = x + Box + 10, top = y + name.Count * L + 1;
		for (int i = 0; i < parts.Count; i++)
		{
			var (type, need, any) = parts[i];
			float cx = at + i % per * step, ty = top + i / per * (Cell + 3);
			Book.Thing(any.Length > 1 ? any.Prepend(type).Distinct().Take(6).ToArray() : new[] { type }, cx, ty, Cell, Cell, tick: false);
			if (any.Sum(Book.Owned) >= need)
				Book.Over(() => Book.Medal("Done", cx + Cell - 4, ty + 4, Color.White));
		}
	}
}

/// <summary>What the next boss will open: only shadows of the things, and whom to beat for them.</summary>
internal class CraftLater : Block
{
	private readonly int stage, per, seed;
	private readonly List<int> l;
	private readonly List<string> text;
	private const float Cell = 38, S = .90f, L = 21;
	public CraftLater(int stage, List<Entry> all, int seed, float w)
	{
		(this.stage, this.seed, W) = (stage, seed, w);
		l = all.Select(e => e.Type).ToList();
		string who = stage < GuideData.Bosses ? GuideData.Chapters[stage].k switch { "twins" => FargoGuide.T("CraftAnyMech"), "prime" => FargoGuide.T("CraftAllMech"), "hm" => GuideData.Chapters.Find(c => c.k == "wof").Name, _ => GuideData.Chapters[stage].Name } : "";
		text = Fit(FargoGuide.T("CraftLaterText", who, l.Count), w - 62, S);
		per = Math.Max(1, (int)((w + 8) / (Cell + 8)));
		H = Math.Max(54, text.Count * L) + 8 + (l.Count + per - 1) / per * (Cell + 8);
	}
	public override void Draw(float x, float y)
	{
		int c = GuideData.Chapters[stage].k == "hm" ? GuideData.Chapters.FindIndex(q => q.k == "wof") : stage;
		bool on = Book.In(x, y, 54, 54);
		Book.Ring(x + 1, y + 1, 50, 50, on ? Book.Red : Book.Accent, 1.8f, seed, 1.12f);
		Book.Icon(c, x + 26, y + 26, 38);
		if (on)
			Book.LeadTo(c, GuideData.Chapters[c].Name);
		Text(text, x + 62, y + Math.Max(0, (54 - text.Count * L) / 2), S, L, Book.Ink);
		y += Math.Max(54, text.Count * L) + 8;
		for (int i = 0; i < l.Count; i++)
		{
			var t = Measure.Ready(TextureAssets.Item[l[i]]);
			Book.Pixels(t, Main.itemAnimations[l[i]]?.GetFrame(t) ?? t.Bounds, x + i % per * (Cell + 8) + Cell / 2, y + i / per * (Cell + 8) + Cell / 2, Cell, Cell, 1.6f, new Color(70, 48, 44) * .55f, false);
		}
	}
}

internal static partial class Pages
{
	/// <summary>What can be made now: first what is ready, then what lacks little, then what is new, and at the end what the next boss opens.</summary>
	private static List<Page> Crafts(Chapter c)
	{
		New(0);
		var title = new Heading(c.Name, .62f, rng.Next(1000));
		Put(title, R(-4, 8), R(0, 5));
		sheet.Mark(0, 0, title.W + 10, title.H + 4);
		floor = title.H + 9;
		var now = Smithy.Now();
		var made = now.Where(m => Collected.Had(m.Type)).ToList();
		var open = now.Except(made).ToList();
		var ready = open.Where(m => m.Ready).ToList();
		var near = open.Where(m => !m.Ready && m.Have > 0).OrderByDescending(m => m.Have).ThenByDescending(m => m.E.Stage).Take(8).ToList();
		int last = open.Select(m => m.E.Stage).DefaultIfEmpty(0).Max();
		var fresh = open.Except(ready).Except(near).Where(m => m.E.Stage == last).Take(12).ToList();
		var rest = open.Except(ready).Except(near).Except(fresh).OrderByDescending(m => m.E.Stage).ToList();
		Write(c.Hint, .92f);
		Write(FargoGuide.T(ready.Count > 0 ? "CraftCount" : "CraftNone", made.Count, now.Count, ready.Count), .92f, ready.Count > 0 ? Book.Green : Book.Faded);
		float[] some = { 204, 212, 424 }, half = { 204, 212 };
		void Cards(List<Smithy.Make> l, string head, bool hint)
		{
			for (int i = 0; i < l.Count; i++)
			{
				var m = l[i];
				int seed = note++;
				Block Card(float w) => new CraftCard(m, seed, w, hint);
				var widths = l.Count == 1 || i == 0 && l.Count % 2 == 1 ? some : half;
				if (i == 0)
					Head(head, Card, widths);
				else
					Place(Card, widths);
			}
		}
		Cards(ready, "CraftReady", false);
		if (ready.Count + near.Count > 0)
			Place(w => new Note(FargoGuide.T("CraftTree"), w), 212, 250, 300);
		Cards(near, "CraftNear", true);
		Cards(fresh, "CraftFresh", true);
		if (Smithy.Later() is { stage: > 0 } next)
			Head("CraftLater", w => new CraftLater(next.stage, next.l, note, w), 212, 270, 330, 424);
		if (rest.Count > 0)
			for (int i = 0; i < rest.Count; i++)
			{
				var m = rest[i];
				int seed = note++;
				Block Row(float w) => new CraftRow(m, seed, w);
				if (i == 0)
					Head("CraftRest", Row, half);
				else
					Place(Row, half);
			}
		if (made.Count > 0)
			Heap(made.Select(m => (new[] { m.Type }, (string)null)).ToList(), 40, "CraftMade");
		return End();
	}
}
