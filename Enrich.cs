using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Where to read more: an article about the world, a chapter of the handbook or of a boss.</summary>
internal class Further : Block
{
	private readonly int page, chapter, seed;
	private readonly List<string> name, note;
	private const float S = .96f, L = 22.6f, NS = .84f, NL = 19.2f, Box = 44;
	/// <param name="page">Number of the page, or 0 when it is a chapter.</param>
	public Further(int page, int chapter, string name, string note, int seed, float w)
	{
		this.page = page;
		this.chapter = chapter;
		this.seed = seed;
		this.name = Fit(name, w - Box - 10, S);
		this.note = Fit(note, w - Box - 10, NS);
		W = Math.Min(w, Box + 10 + Math.Max(this.name.Max(q => Book.Width(q, S)), this.note.Count == 0 ? 0 : this.note.Max(q => Book.Width(q, NS))) + 3);
		H = Math.Max(Box, this.name.Count * L + 2 + this.note.Count * NL) + 5;
		Tilt = Lean(seed, .016f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x - 2, y - 2, W + 4, H + 2);
		if (chapter >= 0)
			Book.Icon(chapter, x + Box / 2, y + Box / 2, Box);
		else if (page == Lore.Road)
			Book.Pixels(Measure.Ready(Terraria.GameContent.TextureAssets.Item[Terraria.ID.ItemID.TrifoldMap]), null, x + Box / 2, y + Box / 2, Box - 4, Box - 4);
		else if (Lore.Article(page)?.i is { } i && WorldPic(i) is var id && id != 0)
			WorldMark.Draw(id, x, y, Box);
		else if (Wild.View(Wild.Name(page)) is { } v)
		{
			Book.Fill(v.t, x, y + 6, Box, Box * .7f, v.c.R + v.c.G + v.c.B < 240 ? Color.Lerp(v.c, Color.White, .38f) : v.c);
			if (Wild.Glow(v.t) is > 0 and var glow)
				Book.Fill(v.t, x, y + 6, Box, Box * .7f, new Color(glow, glow, glow, 0f));
			Book.Frame(x, y + 6, Box, Box * .7f, Book.Ink * .75f, 1.3f, seed);
		}
		else
			Book.Icon(-3, x + Box / 2, y + Box / 2, Box);
		var c = on ? Book.Red : Book.Accent;
		Text(name, x + Box + 10, y, S, L, c);
		Book.Under(x + Box + 10, y + name.Count * L - 2, Book.Width(name[^1], S), c * (on ? 1 : .6f), on ? 1.9f : 1.1f, seed);
		Text(note, x + Box + 10, y + name.Count * L + 2, NS, NL, Book.Ink);
		if (!on)
			return;
		if (chapter >= 0)
			Book.LeadTo(chapter, name[0]);
		else
			Book.Lead(page);
	}
	private static int WorldPic(string i) => !i.StartsWith("n:") ? GuideData.Item(char.IsDigit(i[0]) ? "Terraria/" + i : i) : int.TryParse(i[2..], out int n) ? -n : ModContent.TryFind(i[2..], out ModNPC m) ? -m.Type : 0;
}

internal static partial class Pages
{
	/// <summary>Blocks that say something. Only they count when a page is asked whether it is empty.</summary>
	private static bool Says(Block b) => b is not (Backdrop or Edge or Link or Trace or Attempt or Doodle or Sketch or Drawing);

	private static float Said(Page p) => p.Blocks.Where(q => Says(q.b)).Sum(q => q.b.W * q.b.H) / (Page.Width * Page.Height);

	private static List<Bit> allFacts;
	/// <summary>Everything the chapters and the handbook say about a thing or a creature.</summary>
	private static IEnumerable<Bit> Known(HashSet<int> ids)
	{
		allFacts ??= GuideData.Chapters.Where(c => c.facts != null).SelectMany(c => c.facts).ToList();
		return allFacts.Where(q => (ids.Contains(q.Item) || q.Npc > 0 && ids.Contains(-q.Npc)) && !loose.IsMatch(q.Text)).DistinctBy(q => q.Text);
	}

	/// <summary>Articles and chapters that go on where the page of an item ends.</summary>
	private static IEnumerable<(int page, int chapter)> More(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		(int, int) Art(string k) => (global::FargoGuide.Lore.Page(k), -1);
		(int, int) Chapter(string k) => (0, GuideData.Chapters.FindIndex(c => c.k == k));
		string kind = Kinds.Of(type);
		if (i.bait > 0 || i.fishingPole > 0 || i.questItem || ItemID.Sets.IsFishingCrate[type] || kind == "fish")
			yield return Art("fishing");
		if (i.mech || i.createTile >= 0 && (Main.tileFrameImportant[i.createTile] && (TileID.Sets.IsAMechanism[i.createTile] || i.createTile is TileID.Teleporter or TileID.LogicGate)))
			yield return Art("wires");
		if (i.healLife > 0 || i.healMana > 0 || kind is "potion" or "food" || ItemID.Sets.IsFood[type])
			yield return Chapter("g_buffs");
		if (kind is "melee" or "ranged" or "magic" or "summon" || i.accessory)
			yield return Art("modifiers");
		if (kind is "armor" or "melee" or "ranged" or "magic" or "summon" || i.accessory || i.wingSlot >= 0)
			yield return Chapter("g_gear");
		if (ItemID.Sets.ShimmerTransformToItem[type] > 0)
			yield return Art("shimmer");
		if (i.shoot > 0 && Main.projHook[i.shoot])
			yield return Chapter("g_gear");
		if (Origin.Of(type)?.k is "chest" or "world")
			yield return Art("sites");
		if (ItemID.Sets.IsAKite[type] || type is ItemID.LadyBug or ItemID.GoldLadyBug or ItemID.GardenGnome)
			yield return Art("luck");
		if (i.createTile >= 0 && (TileID.Sets.Corrupt[i.createTile] || TileID.Sets.Crimson[i.createTile] || TileID.Sets.Hallow[i.createTile]))
			yield return Art("spread");
		if (type is ItemID.WaterBucket or ItemID.LavaBucket or ItemID.HoneyBucket or ItemID.EmptyBucket || ItemID.Sets.AlsoABuildingItem[type] && i.tileBoost > 0)
			yield return Art("liquids");
		if (type is >= ItemID.Daybloom and <= ItemID.Fireblossom || i.createTile is TileID.ImmatureHerbs or TileID.PlanterBox)
			yield return Chapter("g_farm");
		if (i.ammo > 0 && i.damage > 0 && i.createTile < 0 || i.shoot > 0 && Main.projHook[i.shoot] || i.mountType >= 0)
			yield return Chapter("g_gear");
		if (i.dye > 0 || i.hairDye > 0 || i.makeNPC > 0 && ContentSamples.NpcsByNetId[i.makeNPC].townNPC)
			yield return Chapter("g_home");
		// a crate is caught, it is no furniture
		if (ItemID.Sets.IsFishingCrate[type])
			yield break;
		if (i.createTile >= 0 && Main.tileFrameImportant[i.createTile])
			yield return Chapter("g_home");
		else if (i.createTile >= 0 || i.createWall > 0)
			yield return Chapter("g_build");
	}

	/// <summary>
	/// The last pages of an article never stay empty. First it gets everything else the book knows about its subject,
	/// then the notes are shared between both pages of the spread.
	/// </summary>
	/// <param name="ids">What it is about: items as they are, creatures with a minus. The first one is the subject itself.</param>
	private static void Round(IReadOnlyList<int> ids, IEnumerable<(int page, int chapter)> more)
	{
		if (pages.Count % 2 == 1)
			New(0);
		var (l, r) = (pages[^2], pages[^1]);
		if (Said(r) > .22f && Said(l) > .16f)
			return;
		var before = pages.SelectMany(p => p.Blocks).SelectMany(q => q.b.Things).ToHashSet();
		var links = more.Where(q => q.page != 0 || q.chapter >= 0 && Progress.Unlocked(q.chapter)).Distinct().Take(4).ToList();
		var extra = Known(ids.Take(1).ToHashSet()).Concat(Known(ids.Skip(1).ToHashSet()).Where(Named).Take(4)).DistinctBy(q => q.Text).Take(6).ToList();
		// nothing is known and nothing suits: a plain material is got by hunting and searching
		if (links.Count == 0 && extra.Count == 0)
			links = Next("@g_farm", "sites").Where(q => q.page != 0 || Progress.Unlocked(q.chapter)).ToList();
		dense = false;
		// a page with hardly a word gets something in any case
		bool Room() => Said(r) < .22f || Said(l) + Said(r) < .62f;
		void On(Page p, Func<float, Block> make, params float[] widths)
		{
			(target, sheet, floor) = (p, p.Sheet, 0);
			Try(make, widths);
			(target, sheet) = (null, pages[^1].Sheet);
		}
		int n = 0;
		if (extra.Count > 0 && Room())
		{
			int seed = note++;
			var first = extra.Take(3).ToList();
			On(r, w => new Titled(new Heading(FargoGuide.T("AlsoKnown"), .43f, seed, 360), new Grid(first.Select((q, i) => (Func<float, Block>)(z => new Fact(q, seed + i, z))), w), seed), first.Count > 1 ? new[] { 420f, 400 } : new[] { 300f, 326, 276 });
			foreach (var q in extra.Skip(3))
				if (Room())
					On(Said(r) <= Said(l) ? r : l, w => new Fact(q, seed + 7 + n++, w), 206, 230, 262);
		}
		if (links.Count > 0 && Room())
		{
			int seed = note++;
			Block Way(int i, float w)
			{
				var (page, c) = links[i];
				if (c < 0 && !global::FargoGuide.Lore.Is(page))
					return new Further(page, -1, Wild.Name(page), FargoGuide.T("Live", Wild.Living(Wild.Name(page)).Count), seed + i, w);
				return new Further(page, c, c >= 0 ? GuideData.Chapters[c].Name : global::FargoGuide.Lore.Name(page), c >= 0 ? GuideData.Chapters[c].Sub : LoreData.Say(global::FargoGuide.Lore.Article(page).s), seed + i, w);
			}
			On(Said(r) <= Said(l) ? r : l, w => new Titled(new Heading(FargoGuide.T("ReadMore"), .43f, seed + 1, 360), new Grid(Enumerable.Range(0, links.Count).Select(i => (Func<float, Block>)(z => Way(i, z))), w), seed + 1), links.Count > 1 ? new[] { 420f, 400 } : new[] { 240f, 280 });
		}
		Share(l, r);
	}

	/// <summary>When one page of the last spread is full of notes and the other one is empty, some of them move over.</summary>
	private static void Share(Page l, Page r)
	{
		if (Said(r) > .20f || l == pages[0] && l.Blocks.Count(q => Says(q.b)) < 5)
			return;
		var told = l.Blocks.Where(q => Says(q.b) && q.b is Titled or Fact or Remarks or Photo or Lair or Way or Scatter or Herd or Demo or Grid or Pile or Gain or Tool or Kit or Income).Where(q => l != pages[0] || q.b is Titled).OrderByDescending(q => q.y).ToList();
		if (told.Count < 2)
			return;
		float all = told.Sum(q => q.b.W * q.b.H), moved = 0;
		foreach (var q in told)
		{
			if (moved > all * .38f || told.Count - told.IndexOf(q) <= 1)
				break;
			(target, sheet, floor) = (r, r.Sheet, 0);
			bool ok = Try(_ => q.b, new[] { q.b.W });
			(target, sheet) = (null, pages[^1].Sheet);
			if (!ok)
				continue;
			l.Blocks.Remove(q);
			moved += q.b.W * q.b.H;
		}
		if (moved == 0)
			return;
		// the paper they stood on is free again
		l.Sheet.Clear();
		foreach (var (b, x, y) in l.Blocks)
			if (b is not (Backdrop or Edge or Link))
				b.Occupy(l.Sheet, x, y);
	}
}
