using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace FargoGuide;

/// <summary>A piece of furniture as it stands in the world, with a line about it.</summary>
internal class Placed : Block
{
	private readonly int tile, cw, ch;
	internal readonly List<(int fx, int fy)> cells = new();
	private readonly List<string> text;
	private readonly float c, left;
	private const float S = .84f, L = 19.4f;
	public Placed(int tile, int style, TileObjectData d, string words, float w)
	{
		this.tile = tile;
		(cw, ch) = (d.Width, d.Height);
		// the game finds the picture of a style on the sheet in the same way
		int over = 0, wrap = d.StyleWrapLimitVisualOverride ?? d.StyleWrapLimit;
		style = d.CalculatePlacementStyle(style, 0, 0) + d.DrawStyleOffset;
		if (wrap > 0)
		{
			over = style / wrap * (d.styleLineSkipVisualOverride ?? d.StyleLineSkip);
			style %= wrap;
		}
		int x0 = d.CoordinateFullWidth * (d.StyleHorizontal ? style : over), y0 = d.CoordinateFullHeight * (d.StyleHorizontal ? over : style);
		for (int j = 0, y = y0; j < ch; y += d.CoordinateHeights[j] + d.CoordinatePadding, j++)
			for (int i = 0; i < cw; i++)
				cells.Add((x0 + i * (d.CoordinateWidth + d.CoordinatePadding), y));
		c = Math.Clamp(Math.Min(120f / cw, 104f / ch), 12, 26);
		bool beside = w - cw * c - 14 > 120;
		left = beside ? cw * c + 14 : 0;
		text = Fit(words, w - left, S);
		W = Math.Min(w, Math.Max(cw * c, left + text.Max(q => Book.Width(q, S)) + 4));
		H = beside ? Math.Max(ch * c + 6, text.Count * L) + 6 : ch * c + 12 + text.Count * L;
	}
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < cells.Count; i++)
			Book.Cell(tile, cells[i].fx, cells[i].fy, x + i % cw * c, y + i / cw * c, c + .3f);
		Book.Line(new[] { new Vector2(x - 5, y + ch * c + 2), new Vector2(x + cw * c / 2, y + ch * c + 3), new Vector2(x + cw * c + 6, y + ch * c + 1.5f) }, Book.Ink * .7f, 1.5f, tile, .5f);
		Text(text, x + left, y + (left > 0 ? Math.Max(0, (ch * c - text.Count * L) / 2) : ch * c + 9), S, L, Book.Ink);
	}
}

internal static partial class Pages
{
	private static readonly Dictionary<(int type, bool crimson), List<Recipe>> real = new();

	/// <summary>Things that nobody counts: they stand in every recipe book, but nobody plans them.</summary>
	private static readonly HashSet<int> usual = new() { ItemID.Bottle, ItemID.BottledWater, ItemID.Glass, ItemID.Torch, ItemID.Wood };

	/// <summary>Recipe of a thing that has to be made: one that is found, bought or dropped has none.</summary>
	private static Recipe Step(int type) => !usual.Contains(type) && Made(type) && !Bought(type) ? Real(type)[0] : null;

	/// <summary>A trader has it, and only a mod adds a way to make it: everybody buys such a thing.</summary>
	private static bool Bought(int type) => Origin.Of(type) == null && Sources.Sellers(type).Count > 0 && Real(type) is { Count: > 0 } l && l[0].Mod != null;

	/// <summary>In a few words where a thing comes from, and who has it.</summary>
	/// <param name="brief">The recipe is long, so only a name or a place is wanted.</param>
	internal static (string words, int mob) Whence(int type, bool brief = false)
	{
		var drops = Sources.Drops(type);
		int mob = drops.Count > 0 ? drops[0].npc : 0;
		if (Info.Short(GuideData.Source(type)) is { Length: > 0 } own && (!brief || own.Length < 45))
			return (own, mob);
		var o = Origin.Of(type);
		bool made = Real(type).Count > 0;
		if (o == null && made && drops.Count == 0 && !Bought(type) || o is { k: "craft" } && made)
			return (FargoGuide.T("Craftable"), 0);
		if (drops.Count > 0 && o is null or { k: "mob" or "boss" or "event" or "craft" } && mob > 0)
			return ((Progress.ChapterOf(mob) is { } c ? GuideData.Chapters.Find(q => q.k == c).Name : Lang.GetNPCNameValue(mob)) + ", " + Odds.Say(drops[0].d), mob);
		string at = Wild.Called(o?.p);
		if (o is { k: "fish" or "chest" or "world" })
			return (FargoGuide.T("Src_" + o.k) + (at != null ? ": " + at : ""), 0);
		if (Sources.Sellers(type) is { Count: > 0 } l)
			return (FargoGuide.T("Src_shop") + ": " + Lang.GetNPCNameValue(l[0].Npc), l[0].Npc);
		if (Sources.Anyone(type) is { } any)
			return (FargoGuide.T("SrcAnyone") + ", " + Odds.Whole(any), 0);
		return (at ?? "", 0);
	}

	/// <summary>Where to get it: words, the place, who drops it, who sells it, where else it lies.</summary>
	private static void Whereabouts(int type, Entry e, string place)
	{
		var from = Origin.Of(type);
		var drops = Sources.Drops(type).DistinctBy(q => Lang.GetNPCNameValue(q.npc)).ToList();
		var sellers = Sources.Sellers(type);
		string head = "HowGet";
		void Say(Func<float, Block> make, params float[] widths)
		{
			if (head != null)
				Head(head, make, widths);
			else
				Place(make, widths);
			head = null;
		}
		if (from != null && from.Text.Length > 0)
		{
			int seed = note++;
			// a boss that stands among those who drop it is not named twice
			var met = drops.Select(q => Progress.ChapterOf(q.npc)).Where(k => k != null).ToHashSet();
			var trail = from.b is { Length: > 0 } && from.b.Any(met.Contains) ? new Origin { k = from.k, p = from.p, t = from.t, pick = from.pick, b = from.b.Where(k => !met.Contains(k)).ToArray() } : from;
			Say(w => new Trail(trail, seed, w), 206, 230, 262, 300);
		}
		else if (e?.Lines is { Length: > 0 } lines && drops.Count == 0 && sellers.Count == 0 && Real(type).Count == 0)
			Say(w => new TextBlock(string.Join("\n", lines), .94f, Book.Ink, w), 206, 230, 262, 300);
		if (place != null && Wild.View(place) != null)
		{
			int seed = note++;
			Say(w => new Photo(place, 0, w, seed), 190, 206, 220);
		}

		// ---- who drops it
		string Home(int npc) => Progress.ChapterOf(npc) == null ? Wild.Places(npc).FirstOrDefault(p => p != place)?.ToLower() : null;
		var givers = new List<Func<float, Block>>();
		int from0 = note;
		note += 8;
		var any = Sources.Anyone(type);
		if (any != null)
			givers.Add(w => new Giver(0, any, false, null, from0 + 7, w));
		// those who give it in exactly the same way stand together, the words about it are said once
		string Same((int npc, Drop d, bool ev) q) => Odds.Say(q.d) + "|" + q.d.When + "|" + q.d.Bag + q.ev;
		var bands = drops.GroupBy(Same).Where(g => g.Count() > 2).Select(g => g.ToList()).ToList();
		var alone = drops.Where(q => bands.All(b => !b.Contains(q))).ToList();
		var first = alone.Take(alone.Count > 6 ? 2 : 6).ToList();
		// a thing that falls only in another world has to say so, or the fight would be for nothing
		var far = drops.Count == 0 && any == null ? Sources.Far(type).DistinctBy(q => Lang.GetNPCNameValue(q.npc)).Take(4).ToList() : new();
		for (int i = 0; i < first.Count; i++)
		{
			var (npc, d, ev) = first[i];
			int seed = from0 + i;
			givers.Add(w => new Giver(npc, d, ev, alone.Count < 7 ? Home(npc) : null, seed, w));
		}
		for (int i = 0; i < far.Count; i++)
		{
			var (npc, d) = far[i];
			int seed = from0 + i;
			givers.Add(w => new Giver(npc, d, false, Home(npc), seed, w));
		}
		var rest = alone.Skip(first.Count).ToList();
		var parts = new List<(Func<float, Block> make, bool wide)>();
		if (givers.Count > 0)
			parts.Add((w => new Grid(givers, w), givers.Count > 1));
		Block Crowd(List<(int npc, Drop d, bool ev)> l, bool numbers, float w)
		{
			var shown = l.Take(l.Count > 21 ? 20 : 21).ToList();
			bool many = numbers && shown.Any(q => q.d.Max > 1);
			var cells = shown.Select(q => new Stock.Cell(new[] { -q.npc }, numbers ? Pct(q.d.Rate) : null, !many ? null : Odds.Amount(q.d) is { Length: > 0 } n ? n : "×1", Odds.Whole(q.d) + (q.ev ? ", " + When.Low(Odds.Only(q.d, true)) : "")));
			var tally = new Stock(cells, w);
			return l.Count == shown.Count ? tally : new Pile(new Block[] { tally, new TextBlock(FargoGuide.T("SrcMore", l.Count - shown.Count), .80f, Book.Faded, w, after: 0) }, 3);
		}
		if (rest.Count > 0)
			parts.Add((w => Crowd(rest, true, w), true));
		foreach (var band in bands)
		{
			var d = band[0].d;
			string words = When.Up(FargoGuide.T("SrcOdds", string.Join(", ", new[] { Odds.Whole(d), band[0].ev ? When.Low(Odds.Only(d, true)) : null }.Where(t => t != null)))) + ":";
			int seed = note;
			note += 6;
			parts.Add((w => new Pile(new Block[] { new TextBlock(words, .90f, Book.Ink, w, after: 2), band.Count > 6 ? Crowd(band, false, w) : new Grid(band.Select((q, i) => (Func<float, Block>)(z => new Way(Lang.GetNPCNameValue(q.npc), -q.npc, q.npc, seed + i, z, .90f))), w) }, 4), true));
		}
		if (parts.Count > 0)
		{
			float[] widths = parts.Any(p => p.wide) ? new[] { givers.Count == 2 && parts.Count == 1 ? 206f : 424, 424 } : new[] { 206f, 230 };
			if (new Pile(parts.Select(p => p.make(424)), 9).H < 400)
				Head("SrcDrops", w => parts.Count == 1 ? parts[0].make(w) : new Pile(parts.Select(p => p.make(w)), 9), widths);
			else
				foreach (var p in parts)
					Head("SrcDrops", p.make, widths);
		}

		// ---- who sells it
		if (sellers.Count > 0)
		{
			int seed = note;
			note += 6;
			Head("SrcShop", w => new Grid(sellers.Take(6).Select((o, i) => (Func<float, Block>)(z => new Vendor(o, seed + i, z))).Concat(sellers.Count > 6 ? new Func<float, Block>[] { z => new TextBlock(FargoGuide.T("SrcMore", sellers.Count - 6), .84f, Book.Faded, z) } : Array.Empty<Func<float, Block>>()), w), sellers.Count > 3 ? new[] { 424f } : sellers.Count == 2 ? new[] { 206f, 230, 424 } : new[] { 206f, 230 });
		}
		var boxes = Sources.Boxes(type).Where(q => q.d.Rate >= .00001f).Take(12).ToList();
		// a few boxes are called by their names, a row of nameless pictures needs at least four of them
		if (boxes.Count is > 0 and < 4)
		{
			int seed = note;
			note += 4;
			Head("InBoxes", true, w => new Pile(boxes.Select((q, i) => (Block)new Kin(new[] { q.box }, Odds.Whole(q.d), seed + i, w)), 6), new[] { 206f, 240 });
		}
		else if (boxes.Count > 0)
			Head("InBoxes", true, w => new Stock(boxes.Select(q => Chance(q.box, q.d, boxes.Any(z => z.d.Max > 1))), w), boxes.Count > 5 ? new[] { 280f, 340, 424 } : new[] { 206f, 260 });
	}

	/// <summary>Thing with its chance and amount.</summary>
	private static Stock.Cell Chance(int item, Drop d, bool many) => new(new[] { item }, Pct(d.Rate), !many ? null : Odds.Amount(d) is { Length: > 0 } n ? n : "×1", d.When.Length > 0 || Odds.Else(d).Length > 0 || Odds.Only(d) != null ? Odds.Whole(d) : null);

	/// <summary>What lies in a crate, a bag or a present: every thing with its chance.</summary>
	private static void Contents(int type)
	{
		var l = Progress.Inside(type).OrderByDescending(d => d.Rate).ToList();
		for (int i = 0; i < Math.Min(l.Count, 63);)
		{
			int n = l.Count - i is > 21 and < 28 ? 14 : 21;
			var part = l.Skip(i).Take(n).ToList();
			bool many = part.Any(d => d.Max > 1);
			float[] widths = part.Count > 6 ? new[] { 330f, 380, 424 } : new[] { 206f, 270 };
			if (i == 0)
				Head("WhatInside", w => new Stock(part.Select(d => Chance(d.Type, d, many)), w), widths);
			else
				Below(w => new Stock(part.Select(d => Chance(d.Type, d, many)), w), widths);
			i += n;
		}
	}

	private static readonly (string key, int item)[] signs =
	{
		("Conditions.NearWater", ItemID.WaterBucket), ("Conditions.NearLava", ItemID.LavaBucket), ("Conditions.NearHoney", ItemID.HoneyBucket), ("Conditions.NearShimmer", ItemID.BottomlessShimmerBucket),
		("Conditions.InGraveyard", ItemID.Tombstone), ("Conditions.InSnow", ItemID.SnowBlock), ("Conditions.InHardmode", ItemID.Pwnhammer),
	};

	/// <summary>How it is made: one recipe with everything about its parts, the others in a line each, and the whole tree if the parts are made too.</summary>
	private static void Made1(int type)
	{
		var rs = Real(type);
		if (rs.Count > 0)
		{
			var r = rs[0];
			int seed = note;
			note += 20;
			var parts = new List<Func<float, Block>>();
			// where it is made is as important as what of: a long recipe never pushes it to another page
			var bench = new List<Func<float, Block>>();
			for (int n = 0; n < r.requiredItem.Count; n++)
			{
				int k = n;
				// the long story of the same bosses is already told under "how to get it"
				bool brief = r.requiredItem.Count > 5 || Origin.Of(type)?.b is { Length: > 0 } mine && Origin.Of(r.requiredItem[k].type)?.b is { } its && its.Intersect(mine).Any();
				string said = Whence(r.requiredItem[k].type, brief).words;
				bool quiet = said.Length > 40 && r.requiredItem.Take(k).Any(q => Whence(q.type, brief).words == said);
				parts.Add(w => new Piece(r, r.requiredItem[k], k + r.RecipeIndex, w, quiet, brief));
			}
			foreach (int tile in r.requiredTile.Where(t => t >= 0))
			{
				bool also = tile != r.requiredTile[0];
				bench.Add(w => new Bench(tile, also ? 1 : r.createItem.stack, seed + 9, w, also));
			}
			if (r.requiredTile.All(t => t < 0))
				bench.Add(w => new TextBlock(FargoGuide.T("ByHand") + (r.createItem.stack > 1 ? " " + FargoGuide.T("Makes", r.createItem.stack) : ""), .88f, Book.Ink, w));
			foreach (var c in r.Conditions)
				if (When.One(c) is { Length: > 0 } need)
				{
					string text = FargoGuide.T("SrcNeeds", need);
					int sign = signs.FirstOrDefault(q => q.key == c.Description.Key).item;
					bench.Add(sign > 0 ? w => new Fact(new Bit { i = "Terraria/" + sign, t = new[] { text, text } }, seed + 11, w) : w => new TextBlock(text, .88f, Book.Ink, w));
				}
			// of what does not fit with its whole story the name and the amount stand below
			int most = Math.Clamp(10 - bench.Count, 1, parts.Count);
			Block Whole(float w, int n)
			{
				var grid = new Grid(parts.Take(n).Concat(bench), w);
				if (n == parts.Count)
					return grid;
				var more = r.requiredItem.Skip(n).Select((q, i) => (Func<float, Block>)(z => new Kin(GuideData.Variants(r, q.type).Take(14).ToArray(), q.stack > 1 ? "×" + q.stack : "", seed + 12 + i, z))).ToList();
				// dozens of parts are only shown with their amounts
				Block tail = more.Count > 8 ? new Stock(r.requiredItem.Skip(n).Select(q => new Stock.Cell(GuideData.Variants(r, q.type).Take(14).ToArray(), "×" + q.stack, null, null, q.stack)).ToList(), w) : new Grid(more, w);
				return new Pile(new Block[] { grid, tail }, 6);
			}
			while (most > 1 && Whole(424, most).H > (most == parts.Count ? 400 : 428))
				most--;
			Head("Recipe", w => Whole(w, most), most + bench.Count > 3 ? new[] { 424f } : new[] { 208f, 232, 424 });
		}
	}

	/// <summary>The other ways to make it, the whole tree and what has to be gathered for it.</summary>
	private static void HowMade(int type)
	{
		var rs = Real(type);
		if (rs.Count > 0)
		{
			var r = rs[0];
			if (rs.Count > 1)
				Ways(rs.Skip(1).ToList(), "SrcAlso");
			var tree = new CraftTree(type, 420, t => t == type ? r : Step(t));
			if (tree.Levels > 1 && tree.Leaves == 1 && tree.Line() is { Count: < 7 } line)
				Head("SrcTree", w => new Chain(line), 206);
			else if (tree.Levels > 1)
				Head("SrcTree", w => tree, 424);
			if (Total(type) is { Count: > 1 } sum && Step2(r))
			{
				var cells = sum.Take(sum.Count > 45 ? 44 : 45).Select(q => new Stock.Cell(q.any, "×" + q.n, null, null, q.n)).ToList();
				Head("SrcTotal", w => new Pile(new Block[] { new Stock(cells, w, sum.Count > 24 ? 34 : 40) }.Concat(sum.Count > cells.Count ? new[] { new TextBlock(FargoGuide.T("SrcMore", sum.Count - cells.Count), .84f, Book.Faded, w) } : Array.Empty<Block>()), 4), sum.Count > 24 ? new[] { 424f } : sum.Count > 6 ? new[] { 300f, 360, 424 } : new[] { 206f, 270, 330 });
			}
		}
		// one ore for another, there and back: that is an exchange, not a way to make it
		var swap = GuideData.Recipes(type).Except(rs).Where(r => r.requiredItem.All(q => q.createWall <= 0 && !(q.createTile >= 0 && TileID.Sets.Platforms[q.createTile]))).Take(6).ToList();
		if (swap.Count > 0)
			Ways(swap, "SrcSwap");
	}

	/// <summary>Is any part of the recipe made itself.</summary>
	private static bool Step2(Recipe r) => r.requiredItem.Any(q => GuideData.Variants(r, q.type).Count() == 1 && Step(q.type) != null);

	private static void Ways(List<Recipe> l, string head)
	{
		int seed = note;
		note += 10;
		var some = l.Take(l.Count > 8 ? 7 : 8).ToList();
		var lines = some.Select((r, i) => (Func<float, Block>)(w => new Mix(r, seed + i, w, head == "SrcSwap"))).ToList();
		if (l.Count > some.Count)
			lines.Add(w => new TextBlock(FargoGuide.T("SrcWays", l.Count - some.Count), .84f, Book.Faded, w));
		Head(head, w => new Grid(lines, w), lines.Count > 3 ? new[] { 424f } : new[] { 206f, 230, 280 });
	}

	/// <summary>Everything that has to be found for it, counted over all levels.</summary>
	private static List<(int[] any, int n)> Total(int type)
	{
		// first the order in which every thing comes before its parts, then the amounts go down along it
		var order = new List<int>();
		var state = new Dictionary<int, int>();
		var any = new Dictionary<int, int[]>();
		Recipe Of(int t) => any.TryGetValue(t, out var v) && v.Length > 1 ? null : t == type ? Real(t)[0] : Step(t);
		void Walk(int t, int depth)
		{
			state[t] = 1;
			if (depth < 9 && Of(t) is { } r)
				foreach (var q in r.requiredItem)
				{
					any.TryAdd(q.type, GuideData.Variants(r, q.type).Take(14).ToArray());
					if (!state.ContainsKey(q.type))
						Walk(q.type, depth + 1);
				}
			state[t] = 2;
			order.Add(t);
		}
		Walk(type, 0);
		order.Reverse();
		var at = order.Select((t, i) => (t, i)).ToDictionary(q => q.t, q => q.i);
		var need = new Dictionary<int, long> { [type] = 1 };
		var raw = new List<(int[], int)>();
		foreach (int t in order)
		{
			long n = need.GetValueOrDefault(t);
			// a circle of recipes ends where it began
			if (Of(t) is { } r && r.requiredItem.All(q => at[q.type] > at[t]))
			{
				long times = (n + r.createItem.stack - 1) / Math.Max(1, r.createItem.stack);
				foreach (var q in r.requiredItem)
					need[q.type] = need.GetValueOrDefault(q.type) + q.stack * times;
			}
			else if (n > 0)
				raw.Add((any.GetValueOrDefault(t) ?? new[] { t }, (int)Math.Min(n, 99999)));
		}
		return raw.OrderByDescending(q => q.Item2).ToList();
	}

	// ---------- Shimmer ----------
	private static Dictionary<int, List<int>> dipped;
	private static int Counts(int type) => ItemID.Sets.ShimmerCountsAsItem[type] is var t && t != -1 ? t : type;

	/// <summary>What the thing turns into, 0 if it does not, and what has to happen first.</summary>
	private static (int to, string when) Turns(int type)
	{
		int t = Counts(type);
		if (t is ItemID.RodofDiscord or ItemID.Clentaminator or ItemID.BottomlessBucket or ItemID.BottomlessShimmerBucket)
			return (t switch { ItemID.RodofDiscord => ItemID.RodOfHarmony, ItemID.Clentaminator => ItemID.Clentaminator2, ItemID.BottomlessBucket => ItemID.BottomlessShimmerBucket, _ => ItemID.BottomlessBucket }, FargoGuide.T("SrcAfterMoon"));
		if (ContentSamples.ItemsByType[type].createTile == TileID.MusicBoxes)
			return (ItemID.MusicBox, null);
		return (Math.Max(0, ItemID.Sets.ShimmerTransformToItem[t]), null);
	}

	private static List<int> Before(int type)
	{
		if (dipped == null)
		{
			dipped = new();
			foreach (var (t, i) in ContentSamples.ItemsByType.OrderBy(q => q.Key))
				if (t > 0 && !ItemID.Sets.Deprecated[t] && ItemID.Sets.CoinLuckValue[t] <= 0 && Turns(t).to is > 0 and var to && to != t)
					(dipped.TryGetValue(to, out var l) ? l : dipped[to] = new()).Add(t);
		}
		return dipped.GetValueOrDefault(type) ?? new();
	}

	private static readonly int[] moonNames = { ItemID.HeavenforgeBrick, ItemID.LunarRustBrick, ItemID.AstraBrick, ItemID.DarkCelestialBrick, ItemID.MercuryBrick, ItemID.StarRoyaleBrick, ItemID.CryocoreBrick, ItemID.CosmicEmberBrick };

	static partial void ItemShimmer(int type)
	{
		int t = Counts(type), seed = note;
		note += 4;
		var dips = new List<Func<float, Block>>();
		var item = ContentSamples.ItemsByType[type];
		string locked = null;
		Recipe apart = null;
		foreach (int n in ItemID.Sets.CraftingRecipeIndices[t] ?? Array.Empty<int>())
			if (n >= 0 && n < Main.recipe.Length && Main.recipe[n] is { DecraftDisabled: false, Disabled: false } r && (apart == null || !apart.DecraftConditions.All(c => c.IsMet()) && r.DecraftConditions.All(c => c.IsMet())))
				apart = r;
		if (apart != null)
			locked = ShimmerTransforms.RecipeSets.PostGolem[apart.RecipeIndex] ? FargoGuide.T("SrcAfterGolem") : ShimmerTransforms.RecipeSets.PostSkeletron[apart.RecipeIndex] ? FargoGuide.T("SrcAfterSkeletron") : apart.DecraftConditions.Any(c => !c.IsMet()) ? When.Line(When.Words(apart.DecraftConditions)) : null;
		var (to, when) = Turns(type);
		if (ItemID.Sets.CoinLuckValue[t] > 0)
			dips.Add(w => new TextBlock(FargoGuide.T("SrcLuck"), .90f, Book.Ink, w));
		else if (type == ItemID.LunarBar)
			dips.Add(w => new Dip(type, FargoGuide.T("SrcTurns"), moonNames.Select(b => (new[] { b }, 1)), FargoGuide.T("SrcMoon"), seed, w));
		else if (to > 0)
			dips.Add(w => new Dip(type, FargoGuide.T("SrcTurns"), new[] { (new[] { to }, 1) }, Lang.GetItemNameValue(to) + ". " + (when ?? locked), seed, w));
		else if (type == ItemID.GelBalloon)
			dips.Add(w => new Way(Lang.GetNPCNameValue(NPCID.TownSlimeRainbow), -NPCID.TownSlimeRainbow, NPCID.TownSlimeRainbow, seed, w, .92f, FargoGuide.T("SrcFrees")));
		else if (item.makeNPC > 0)
		{
			int npc = NPCID.Sets.ShimmerTransformToNPC[item.makeNPC];
			if (npc > 0)
				dips.Add(w => new Way(Lang.GetNPCNameValue(npc), -npc, npc, seed, w, .92f, FargoGuide.T("SrcBecomes")));
		}
		else if (apart != null)
		{
			var pieces = (apart.customShimmerResults ?? (IEnumerable<Item>)apart.requiredItem).Where(q => q.type > 0).Select(q => (new[] { q.type }, q.stack)).ToList();
			// nearly everything falls apart into exactly what it was made of, a word is enough for that
			bool plainly = apart.customShimmerResults == null && Real(type).FirstOrDefault() == apart;
			if (plainly && Before(type).Count == 0)
			{
				string words = FargoGuide.T("SrcApart") + (apart.createItem.stack > 1 ? " " + FargoGuide.T("SrcEach", apart.createItem.stack) : "") + (locked != null ? " " + locked : "");
				Place(w => new Fact(new Bit { i = "Terraria/" + ItemID.BottomlessShimmerBucket, t = new[] { words, words } }, seed, w), 206, 230, 262);
				return;
			}
			dips.Add(w => new Dip(type, FargoGuide.T("SrcFalls") + (apart.createItem.stack > 1 ? " " + FargoGuide.T("SrcEach", apart.createItem.stack) : ""), pieces, locked, seed, w));
		}
		if (Before(type) is { Count: > 0 } l)
			dips.Add(w => new Dip(0, FargoGuide.T("SrcFrom"), l.Take(12).Select(q => (new[] { q }, 1)), Turns(l[0]).when, seed + 1, w));
		if (dips.Count > 0)
			Head("SrcShimmer", w => new Pile(dips.Select(d => d(w)), 8), 206, 236, 270, 320);
	}

	// ---------- what it is used for ----------
	/// <summary>Things that give an effect by standing nearby or by a click on them, the item itself does not know it. Minutes: 0 while the player stays near.</summary>
	private static readonly Dictionary<int, (int buff, int minutes)> stands = new()
	{
		[ItemID.HeartLantern] = (BuffID.HeartLamp, 0), [ItemID.StarinaBottle] = (BuffID.StarInBottle, 0), [ItemID.Sunflower] = (BuffID.Sunflower, 0), [ItemID.CatBast] = (BuffID.CatBast, 0),
		[ItemID.WaterCandle] = (BuffID.WaterCandle, 0), [ItemID.PeaceCandle] = (BuffID.PeaceCandle, 0), [ItemID.ShadowCandle] = (BuffID.ShadowCandle, 0),
		[ItemID.AmmoBox] = (BuffID.AmmoBox, 30), [ItemID.CrystalBall] = (BuffID.Clairvoyance, 30), [ItemID.BewitchingTable] = (BuffID.Bewitched, 30), [ItemID.SharpeningStation] = (BuffID.Sharpened, 30), [ItemID.WarTable] = (BuffID.WarTable, 30), [ItemID.SliceOfCake] = (BuffID.SugarRush, 2),
	};

	/// <summary>Effect a thing gives to the player, 0 if it gives none. Pets, mounts and minions are something else.</summary>
	private static int EffectLine(int type)
	{
		if (stands.TryGetValue(type, out var s))
			return s.buff;
		var i = ContentSamples.ItemsByType[type];
		if (i.createTile == TileID.Campfire)
			return BuffID.Campfire;
		return i.buffType > 0 && i.buffTime > 0 && i.consumable && i.mountType < 0 && !Main.vanityPet[i.buffType] && !Main.lightPet[i.buffType] ? i.buffType : 0;
	}

	private static string Lasts(int ticks) => ticks >= 3600 ? FargoGuide.T("SrcMinutes", (ticks / 3600f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace(".", FargoGuide.Russian ? "," : ".")) : FargoGuide.T("SrcSeconds", ticks / 60);

	private static Dictionary<int, List<int>> givers0, critters;
	private static Dictionary<int, List<(int npc, string name)>> flags;

	static partial void ItemUse(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		int seed = note;
		note += 8;
		Gives(type, i, seed);
		Hurts(type, i, seed + 1);
		Banner(type, seed + 2);
		Critter(type, i, seed + 3);
		Lure(type, i);
		Sieve(type, i, seed + 4);
		Stand(type, i);
		Workshop(i);
	}

	/// <summary>The effect it gives, for how long, and what else gives the same one.</summary>
	private static void Gives(int type, Item i, int seed)
	{
		int buff = EffectLine(type);
		if (buff <= 0)
			return;
		// what is already written about the thing is not repeated beside its effect
		string does = Info.Clean(Lang.GetBuffDescription(buff)).Replace("\n", " ").Trim().TrimEnd('.');
		if (string.Join(" ", Info.Tooltip(type)).Contains(does, StringComparison.OrdinalIgnoreCase))
			does = "";
		string text = string.Join(" ", new[]
		{
			When.Line(does),
			i.buffTime > 1800 ? null : i.buffTime > 0 ? FargoGuide.T("SrcLasts", Lasts(i.buffTime)) : stands.GetValueOrDefault(type).minutes is > 0 and var m ? FargoGuide.T("SrcClick", Lasts(m * 3600)) : FargoGuide.T("SrcNear"),
			BuffID.Sets.IsAFlaskBuff[buff] ? FargoGuide.T("SrcOneFlask") : null, Main.persistentBuff[buff] ? FargoGuide.T("SrcStays") : null,
		}.Where(t => !string.IsNullOrEmpty(t)));
		Head("SrcGives", w => new BuffWay(buff, text, seed, w), 206, 230, 262);
		if (givers0 == null)
		{
			givers0 = new();
			foreach (var (t, q) in ContentSamples.ItemsByType)
				if (t > 0 && !ItemID.Sets.Deprecated[t] && EffectLine(t) is > 0 and var b)
					(givers0.TryGetValue(b, out var l) ? l : givers0[b] = new()).Add(t);
		}
		var others = givers0[buff].Where(t => t != type).OrderByDescending(t => ContentSamples.ItemsByType[t].buffTime).ThenBy(t => t).ToList();
		// the comparison with other food already stands on the page
		if (others.Count == 0 || Ranks.Near(type).Count > 1)
			return;
		var some = others.Take(others.Count > 21 ? 20 : 21).ToList();
		bool time = some.Any(t => ContentSamples.ItemsByType[t].buffTime > 0);
		Head("SrcSame", true, w => new Stock(some.Select(t => new Stock.Cell(new[] { t }, !time ? null : ContentSamples.ItemsByType[t].buffTime is > 0 and var n ? Lasts(n) : "", null, null)), w, 40), some.Count > 8 ? new[] { 330f, 424 } : some.Count > 3 ? new[] { 206f, 260, 330 } : new[] { 160f, 206 });
	}

	/// <summary>The effect its hits put on enemies and what that does to them.</summary>
	private static void Hurts(int type, Item i, int seed)
	{
		var l = When.Hits(type, i.ammo == AmmoID.Solution ? 0 : i.shoot).Where(q => When.Foe((int)q[0]) != null).ToList();
		if (l.Count == 0)
			return;
		string Text(float[] q) => (q[1] < 100 ? Pct(q[1] / 100) + ", " : "") + (q[2] == q[3] ? FargoGuide.T("SrcSeconds", q[2]) : FargoGuide.T("SrcSeconds", q[2] + "–" + q[3])) + ". " + When.Foe((int)q[0]);
		Head("SrcHurts", w => new Pile(l.Select((q, n) => (Block)new BuffWay((int)q[0], Text(q), seed + n, w)), 6), 206, 230, 262);
	}

	/// <summary>Whose banner it is, how many of them have to be killed for one, what it does and how many are there.</summary>
	private static void Banner(int type, int seed)
	{
		if (flags == null)
		{
			flags = new();
			foreach (var (n, s) in ContentSamples.NpcsByNetId)
				// a green slime is a blue one with another number and another name
				if (Item.NPCtoBanner(s.BannerID()) is > 0 and var b && Item.BannerToItem(b) is > 0 and var f && Lang.GetNPCNameValue(n) is { Length: > 0 } name)
					(flags.TryGetValue(f, out var l) ? l : flags[f] = new()).Add((s.type, name));
		}
		if (!flags.TryGetValue(type, out var who))
			return;
		if (who.Any(q => Lang.GetNPCNameValue(q.npc) == q.name))
			who = who.Where(q => Lang.GetNPCNameValue(q.npc) == q.name).ToList();
		who = who.DistinctBy(q => q.name).ToList();
		int banner = ContentSamples.NpcsByNetId.Values.Select(n => Item.NPCtoBanner(n.BannerID())).First(b => b > 0 && Item.BannerToItem(b) == type);
		var power = ItemID.Sets.BannerStrength[type];
		string text = FargoGuide.T("SrcFlag", Math.Max(1, ItemID.Sets.KillsToBanner[type]), NPC.killCount[banner], Book.Owned(type));
		if (power.Enabled)
			text += " " + FargoGuide.T("SrcFlagPower", Pct((Main.expertMode ? power.ExpertDamageDealt : power.NormalDamageDealt) - 1), Pct(1 - (Main.expertMode ? power.ExpertDamageReceived : power.NormalDamageReceived)));
		Head("SrcWhose", w => new Pile((who.Count > 2 ? new Block[] { new Stock(who.Take(12).Select(q => new Stock.Cell(new[] { -q.npc }, null)), w, 50) } : who.Select((q, k) => (Block)new Way(q.name, -q.npc, Lang.GetNPCNameValue(q.npc) == q.name ? q.npc : 0, seed + k, w, .92f, Wild.Places(q.npc).FirstOrDefault()?.ToLower()))).Append(new TextBlock(text, .90f, Book.Ink, w)), 7), 230, 262, 300);
	}

	/// <summary>A small creature in a net: where and when it lives and what catches it.</summary>
	private static void Critter(int type, Item i, int seed)
	{
		if (critters == null)
		{
			critters = new();
			foreach (var (n, s) in ContentSamples.NpcsByNetId)
				if (n > 0 && s.catchItem > 0)
					(critters.TryGetValue(s.catchItem, out var q) ? q : critters[s.catchItem] = new()).Add(n);
		}
		// butterflies are one creature in many colours, each of them lies in its own jar
		var who = (critters.GetValueOrDefault(type) ?? (i.makeNPC > 0 ? new List<int> { i.makeNPC } : new())).Where(Wild.Has).DistinctBy(Lang.GetNPCNameValue).Take(4).ToList();
		if (who.Count == 0)
			return;
		var spots = who.SelectMany(Wild.Places).Distinct().Take(4).ToList();
		var time = who.SelectMany(Wild.When).Distinct().ToList();
		bool hot = ItemID.Sets.IsLavaBait[type] || who.Any(n => ContentSamples.NpcsByNetId[n].lavaImmune && Wild.Places(n).Any(p => p == Wild.Called("TheUnderworld")));
		var nets = ContentSamples.ItemsByType.Keys.Where(t => t > 0 && t < ItemID.Sets.CatchingTool.Length && (hot ? ItemID.Sets.LavaproofCatchingTool[t] : ItemID.Sets.CatchingTool[t])).Take(5).ToList();
		var l = who.Select((n, k) => (Block)new Way(Lang.GetNPCNameValue(n), -n, n, seed + k, 206, .92f)).ToList();
		l.AddRange(spots.Select((p, k) => (Block)new Way(p, Wild.Page(p), 0, seed + 5 + k, 206, .88f)));
		if (time.Count > 0)
			l.Add(new TextBlock(FargoGuide.T("Comes", string.Join(", ", time).ToLower()) + ".", .88f, Book.Ink, 206));
		if (nets.Count > 0)
		{
			l.Add(new TextBlock(FargoGuide.T(hot ? "SrcHotNet" : "SrcNet"), .88f, Book.Ink, 206, after: 1));
			l.Add(new Stock(nets.Select(t => new Stock.Cell(new[] { t }, null)), 206, 38));
		}
		Head("SrcCatch", w => new Pile(l, 5), 206);
	}

	private static List<int> baits;
	/// <summary>Bait: how often it is lost, and all the others beside it.</summary>
	private static void Lure(int type, Item i)
	{
		// the comparison with other bait already stands on the page
		if (i.bait <= 0 || Ranks.Near(type) is { Count: > 0 })
			return;
		baits ??= ContentSamples.ItemsByType.Where(q => q.Key > 0 && q.Value.bait > 0 && !ItemID.Sets.Deprecated[q.Key]).OrderByDescending(q => q.Value.bait).ThenBy(q => q.Key).Select(q => q.Key).ToList();
		// everything of the same strength stands once, the kinds take turns there
		var l = baits.Where(t => t != type).GroupBy(t => ContentSamples.ItemsByType[t].bait).Select(g => new Stock.Cell(g.Take(14).ToArray(), g.Key + "%")).Take(16).ToList();
		string text = About.Of(type)?.a != null ? FargoGuide.T("SrcBaits") : FargoGuide.T("SrcBait", i.bait, Pct(1 / Math.Max(1, 1 + i.bait / 6f)));
		Head("SrcLure", w => new Pile(new Block[] { new TextBlock(text, .90f, Book.Ink, w), new Stock(l, w, 38) }, 4), 262, 300, 340);
	}

	private static readonly Dictionary<int, int[]> sifted = new()
	{
		[0] = new int[] { ItemID.CopperOre, ItemID.TinOre, ItemID.IronOre, ItemID.LeadOre, ItemID.SilverOre, ItemID.TungstenOre, ItemID.GoldOre, ItemID.PlatinumOre, ItemID.Amethyst, ItemID.Topaz, ItemID.Sapphire, ItemID.Emerald, ItemID.Ruby, ItemID.Diamond, ItemID.Amber, ItemID.AmberMosquito, ItemID.CopperCoin },
		[ItemID.OldShoe] = new int[] { ItemID.ApprenticeBait, ItemID.Snail, ItemID.Worm, ItemID.JourneymanBait },
		[ItemID.LavaMoss] = new int[] { ItemID.GreenMoss, ItemID.BrownMoss, ItemID.RedMoss, ItemID.BlueMoss, ItemID.PurpleMoss },
	};

	/// <summary>What the Extractinator makes of it, and what the one of chlorophyte exchanges it for.</summary>
	private static void Sieve(int type, Item i, int seed)
	{
		var l = new List<Block>();
		int mode = ItemID.Sets.ExtractinatorMode[type];
		if ((mode == ItemID.DesertFossil ? sifted[0].Prepend(ItemID.FossilOre).ToArray() : sifted.GetValueOrDefault(mode)) is { } gets)
		{
			string text = FargoGuide.T("SrcSieve", Lang.GetItemNameValue(ItemID.Extractinator));
			l.Add(new Fact(new Bit { i = "Terraria/" + ItemID.Extractinator, t = new[] { text, text } }, seed, 262));
			l.Add(new Stock(gets.Select(t => new Stock.Cell(new[] { t }, null)), 262, 36));
		}
		try
		{
			var many = i.Clone();
			many.stack = 9999;
			if (ItemTrader.ChlorophyteExtractinator.TryGetTradeOption(many, out var o) && o.GivingITemType > 0)
				l.Add(new Dip(type, FargoGuide.T("SrcTrade", Lang.GetItemNameValue(ItemID.ChlorophyteExtractinator)), new[] { (new[] { o.GivingITemType }, o.GivingItemStack) }, null, seed + 1, 262));
		}
		catch { }
		if (l.Count > 0)
			Head("=" + Lang.GetItemNameValue(ItemID.Extractinator), true, w => new Pile(l, 6), new[] { 262f });
	}

	/// <summary>Furniture: how it looks in the world, how much room it takes, what it is good for in a house.</summary>
	private static void Stand(int type, Item i)
	{
		int tile = i.createTile;
		if (tile < 0 || !Main.tileFrameImportant[tile])
			return;
		TileObjectData d = null;
		try { d = TileObjectData.GetTileData(tile, i.placeStyle); }
		catch { }
		// of a relic only the foot is a tile, the rest floats above it
		if (d == null || d.Width * d.Height < 2 || d.Width > 12 || d.Height > 12 || d.CoordinateHeights == null || d.CoordinateHeights.Length < d.Height || i.master && d.Width == 3 && d.Height == 4)
			return;
		if (tile >= TileID.Count && Measure.Ready(TextureAssets.Tile[tile]) is var sheet0 && (sheet0.Width < d.CoordinateFullWidth - d.CoordinatePadding || sheet0.Height < d.CoordinateFullHeight - d.CoordinatePadding - 2))
			return;
		static bool In(int[] l, int t) => l != null && Array.IndexOf(l, t) >= 0;
		var needs = new List<string>();
		foreach (var (list, k) in new[] { (TileID.Sets.RoomNeeds.CountsAsTable, "SrcTable"), (TileID.Sets.RoomNeeds.CountsAsChair, "SrcChair"), (TileID.Sets.RoomNeeds.CountsAsTorch, "SrcLight"), (TileID.Sets.RoomNeeds.CountsAsDoor, "SrcDoor") })
			if (In(list, tile))
				needs.Add(FargoGuide.T(k));
		string text = FargoGuide.T("SrcSize", d.Width, d.Height) + (needs.Count > 0 ? " " + FargoGuide.T("SrcHouse", string.Join(" " + FargoGuide.T("SrcAnd") + " ", needs)) : "") + (Main.tileLighted[tile] && !needs.Contains(FargoGuide.T("SrcLight")) ? " " + FargoGuide.T("SrcShines") : "");
		int style = Math.Max(0, i.placeStyle);
		Head("SrcPlaced", true, w => new Placed(tile, style, d, text, w), new[] { 206f, 230, 262 });
	}

	// ---------- stations ----------
	private static readonly string[] shelves = { "weapon", "tool", "armor", "acc", "ammo", "potion", "summon", "material", "light", "furniture", "block", "wall", "vanity", "rest" };

	private static string Shelf(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		if (i.pick > 0 || i.axe > 0 || i.hammer > 0 || i.fishingPole > 0)
			return "tool";
		if (i.damage > 0 && !i.accessory && i.ammo == 0)
			return "weapon";
		if (i.ammo > 0 && i.damage > 0)
			return "ammo";
		if (i.accessory)
			return i.vanity ? "vanity" : "acc";
		if (i.vanity || i.dye > 0 || i.hairDye > 0)
			return "vanity";
		if (i.headSlot >= 0 || i.bodySlot >= 0 || i.legSlot >= 0)
			return "armor";
		if (ItemID.Sets.SortingPriorityBossSpawns[type] > -1 && i.consumable && i.createTile < 0)
			return "summon";
		if (i.buffType > 0 && i.consumable || i.healLife > 0 || i.healMana > 0)
			return "potion";
		if (i.createWall > 0)
			return "wall";
		if (i.createTile >= 0)
		{
			if (i.createTile == TileID.MetalBars)
				return "material";
			if (Array.IndexOf(TileID.Sets.RoomNeeds.CountsAsTorch, i.createTile) >= 0)
				return "light";
			return Main.tileFrameImportant[i.createTile] && !TileID.Sets.Platforms[i.createTile] ? "furniture" : "block";
		}
		return i.material ? "material" : "rest";
	}

	/// <summary>A crafting station: which others will do instead, and everything that is made at it, kind by kind.</summary>
	private static void Workshop(Item i)
	{
		int tile = i.createTile;
		if (tile < 0 || Stations.Made(tile) is not { Count: > 0 } made)
			return;
		var twins = Stations.Items(tile).Where(t => t != i.type).ToList();
		var better = Stations.Better(tile).SelectMany(t => Stations.Items(t).Take(1)).Distinct().Take(12).ToList();
		var worse = Stations.Worse(tile).SelectMany(t => Stations.Items(t).Take(1)).Distinct().Take(8).ToList();
		var parts = new List<Func<float, Block>>();
		void Add(string key, List<int> l)
		{
			if (l.Count == 0)
				return;
			parts.Add(w => new Pile(new Block[] { new TextBlock(FargoGuide.T(key), .88f, Book.Ink, w, after: 1), new Stock(l.Select(t => new Stock.Cell(new[] { t }, null)), w, 42) }, 3));
		}
		Add("SrcTwin", twins.Count > 12 ? new() : twins);
		Add("SrcBetter", better);
		Add("SrcWorse", worse);
		if (parts.Count > 0)
			Head("SrcInstead", w => new Pile(parts.Select(p => p(w)), 6), 206, 262, 300);
		foreach (var g in made.GroupBy(Shelf).OrderBy(g => Array.IndexOf(shelves, g.Key)))
		{
			var l = g.OrderBy(t => ContentSamples.ItemsByType[t].rare).ThenBy(t => ContentSamples.ItemsByType[t].value).ThenBy(t => t).ToList();
			string key = tile + g.Key;
			Head("=" + FargoGuide.T("SrcMake", FargoGuide.T("SrcMake_" + g.Key), l.Count), true, w => new Cabinet(key, l, w, g.Key is "light" or "furniture" or "block" or "wall" or "vanity" or "rest" ? 2 : 3), l.Count > 14 ? new[] { 424f } : l.Count > 6 ? new[] { 270f, 330, 424 } : new[] { 206f, 262, 330 });
		}
	}
}
