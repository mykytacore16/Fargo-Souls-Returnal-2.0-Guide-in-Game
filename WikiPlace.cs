using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.Personalities;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>What the game knows about a place: how many blocks make it, who likes to live there, what lies there.</summary>
internal static class Places
{
	private static Dictionary<string, string> keys;
	private static string culture;
	/// <summary>Key of a place by its name in the language of the game.</summary>
	public static string Key(string place)
	{
		if (keys == null || culture != Language.ActiveCulture.Name)
		{
			culture = Language.ActiveCulture.Name;
			var k = new Dictionary<string, string>();
			foreach (string key in LoreData.All.land.Keys)
				if ((key.StartsWith("Mods.") ? Language.GetTextValue(key) : Wild.Called(key)) is { Length: > 0 } name)
					k.TryAdd(name, key);
			keys = k;
		}
		return keys.GetValueOrDefault(place);
	}

	/// <summary>Blocks that make the biome: a picture of one, how many are needed, how many are around the player.</summary>
	public static (int item, int need, int now)? Count(string key)
	{
		var m = Main.SceneMetrics;
		return key switch
		{
			"Jungle" or "UndergroundJungle" => (ItemID.JungleGrassSeeds, SceneMetrics.JungleTileThreshold, m.JungleTileCount),
			"Snow" or "UndergroundSnow" => (ItemID.SnowBlock, SceneMetrics.SnowTileThreshold, m.SnowTileCount),
			"Desert" => (ItemID.SandBlock, SceneMetrics.DesertTileThreshold, m.SandTileCount),
			"TheHallow" or "UndergroundHallow" => (ItemID.PearlstoneBlock, SceneMetrics.HallowTileThreshold, m.HolyTileCount),
			"TheCorruption" or "UndergroundCorruption" => (ItemID.EbonstoneBlock, SceneMetrics.CorruptionTileThreshold, m.EvilTileCount),
			"Crimson" or "UndergroundCrimson" => (ItemID.CrimstoneBlock, SceneMetrics.CrimsonTileThreshold, m.BloodTileCount),
			"SurfaceMushroom" or "UndergroundMushroom" => (ItemID.MushroomGrassSeeds, SceneMetrics.MushroomTileThreshold, m.MushroomTileCount),
			"Meteor" => (ItemID.Meteorite, SceneMetrics.MeteorTileThreshold, m.MeteorTileCount),
			// a tombstone is four tiles
			"Graveyard" => (ItemID.Tombstone, SceneMetrics.GraveyardTileThreshold, m.GraveyardTileCount / 4),
			_ => null,
		};
	}

	/// <summary>How residents call this place, its pylon and the condition of the shops.</summary>
	private static (string home, int pylon, string shop) Town(string key) => key switch
	{
		"Surface" => ("Forest", ItemID.TeleportationPylonPurity, null),
		"Snow" => ("Snow", ItemID.TeleportationPylonSnow, "InSnow"),
		"Desert" => ("Desert", ItemID.TeleportationPylonDesert, "InDesert"),
		"Jungle" => ("Jungle", ItemID.TeleportationPylonJungle, "InJungle"),
		"Ocean" => ("Ocean", ItemID.TeleportationPylonOcean, "InBeach"),
		"TheHallow" => ("Hallow", ItemID.TeleportationPylonHallow, "InHallow"),
		"SurfaceMushroom" => ("Mushroom", ItemID.TeleportationPylonMushroom, "InGlowshroom"),
		"Underground" or "Caverns" => ("NormalUnderground", ItemID.TeleportationPylonUnderground, null),
		"Sky" => ("Mods.Fargowiltas.Biome.Sky", LoreData.Id("Fargowiltas/SpacePylon"), "InSpace"),
		"TheDungeon" => (null, 0, "InDungeon"),
		"TheUnderworld" => (null, 0, "InUnderworldHeight"),
		"Graveyard" => (null, 0, "InGraveyard"),
		"TheCorruption" => (null, 0, "InCorrupt"),
		"Crimson" => (null, 0, "InCrimson"),
		_ => default,
	};
	public static int Pylon(string key) => Town(key).pylon;

	private static PersonalityDatabase moods;
	/// <summary>Residents who like the place and who do not.</summary>
	public static (List<int> like, List<int> hate) Home(string key)
	{
		var res = (like: new List<int>(), hate: new List<int>());
		if (Town(key).home is not { } biome)
			return res;
		try
		{
			moods ??= typeof(ShopHelper).GetField("_database", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(Main.ShopHelper) as PersonalityDatabase;
			for (int n = 1; moods != null && n < NPCLoader.NPCCount; n++)
				if (ContentSamples.NpcsByNetId.TryGetValue(n, out var s) && s.townNPC && moods.TryGetProfileByNPCID(n, out var p) && p != null)
					foreach (var t in p.ShopModifiers.OfType<BiomePreferenceListTrait>().SelectMany(t => t.Preferences).Where(t => t.Biome.NameKey == biome))
						(t.Affection > 0 ? res.like : res.hate).Add(n);
		}
		catch (Exception e) { ModContent.GetInstance<FargoGuide>().Logger.Warn("Homes: " + e.Message); }
		return (res.like.Distinct().ToList(), res.hate.Distinct().ToList());
	}

	private static Dictionary<(string place, string kind), List<int>> found;
	/// <summary>Things that lie here (world), are in chests of this place (chest) or are caught here (fish), as the origins of the things say.</summary>
	public static List<int> Found(string key, string kind)
	{
		if (found == null)
		{
			var f = new Dictionary<(string, string), List<int>>();
			for (int t = 1; t < ItemLoader.ItemCount; t++)
				if (Origin.Of(t) is { p: { Length: > 0 } p, k: "world" or "chest" or "fish" } o)
					(f.TryGetValue((p, o.k), out var l) ? l : f[(p, o.k)] = new()).Add(t);
			found = f;
		}
		return found.GetValueOrDefault((key, kind)) ?? new();
	}

	/// <summary>Goods that are sold only while the player stands here. Pylons have a place of their own.</summary>
	public static List<(int item, int npc)> Shop(string key)
	{
		if (Town(key).shop is not { } field || typeof(Condition).GetField(field, BindingFlags.Static | BindingFlags.Public)?.GetValue(null) is not Condition c)
			return new();
		return NPCShopDatabase.AllShops.SelectMany(s => s.ActiveEntries.Where(e => !e.Item.IsAir && e.Item.createTile != TileID.TeleportationPylon && e.Conditions.Contains(c)).Select(e => (e.Item.type, s.NpcType))).DistinctBy(q => q.type)
			// paintings after everything that can be used
			.OrderBy(q => ContentSamples.ItemsByType[q.type].createTile >= 0 ? 1 : 0).ToList();
	}
}

/// <summary>Icon and name of a chapter that tells more, a click opens it.</summary>
internal class WorldChapter : Block
{
	private readonly int c;
	private readonly string name;
	private readonly float s;
	public WorldChapter(int c, float w)
	{
		this.c = c;
		name = GuideData.Chapters[c].Name;
		s = Math.Min(1f, (w - 62) / Math.Max(1, Book.Width(name, 1)));
		W = 62 + Book.Width(name, s);
		H = 54;
		Tilt = Lean(c, .016f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x, y, W, H);
		Book.Blot(x - 6, y - 4, 62, 60, c, .34f);
		Book.Icon(c, x + 25, y + 25, 48);
		Book.Text(name, x + 60, y + 14, s, on ? Book.Red : Book.Accent);
		Book.Under(x + 60, y + 36, Book.Width(name, s), on ? Book.Red : Book.Accent * .7f, on ? 2.2f : 1.4f, c);
		if (on)
			Book.LeadTo(c, name);
	}
}

internal static partial class Pages
{
	static partial void LandFacts(string place)
	{
		if (Places.Key(place) is not { } key)
			return;
		var land = LoreData.All.land[key];
		int seed = note;
		note += 40;
		// there is enough to show, drawings only fill what stays free
		supply = 0;
		Head("LorePlace", w => new TextBlock(LoreData.Say(land.t), .92f, Book.Ink, w), 206, 230, 262, 320, 424);
		if (land.when != null)
			Head("LoreWhen", w => new TextBlock(LoreData.Say(land.when), .92f, Book.Ink, w), 206, 230, 262, 320, 424);
		// an event has a chapter of its own; a boss of the place is drawn on this page anyway
		if (land.c != null && GuideData.Chapters.FindIndex(c => c.k == land.c) is >= 0 and var chapter && Progress.Unlocked(chapter) && !GuideData.Chapters[chapter].b.Any(b => !b.Mini && Wild.Places(b.Type).Contains(place)))
			Head("LoreChapter", true, w => new WorldChapter(chapter, w), new[] { 212f, 262 });
		if (land.ev != null)
			Place(w => new WorldDanger(FargoGuide.T("LoreEternity"), land.ev.Select(LoreData.Say), Ids(land.save), seed, w), 236, 270, 320, 380, 424);
		var any = (land.any ?? Array.Empty<string[]>()).Select(a => (id: LoreData.Id(a[0]), text: string.Join(", ", new[] { a[1], a[FargoGuide.Russian ? 2 : 3] }.Where(t => t.Length > 0)))).Where(a => a.id > 0).ToList();
		if (any.Count > 0)
			Head("LoreAny", w => new Grid(any.Select((a, i) => (Func<float, Block>)(z => new WorldEntry(a.id, a.text, seed + 1 + i, z))), w), any.Count > 2 ? new[] { 424f, 212 } : new[] { 206f, 230 });
		// what can be taken from here
		var lanes = new List<(string, List<(int, string)>)>();
		void Lane(string name, IEnumerable<int> l)
		{
			var t = l.Distinct().Where(i => i > 0).Take(18).Select(i => (i, ContentSamples.ItemsByType[i].questItem ? FargoGuide.T("LoreQuest") : null)).ToList();
			if (t.Count > 0)
				lanes.Add((FargoGuide.T(name), t));
		}
		Lane("LoreHere", Places.Found(key, "world"));
		Lane("LoreBoxes", Places.Found(key, "chest"));
		Lane("LoreFish", Ids(land.fish).Concat(Places.Found(key, "fish")));
		// a single thing that is shown below anyway is not worth a list
		if (lanes.Count == 1 && lanes[0].Item2.Count == 1 && Places.Count(key)?.item == lanes[0].Item2[0].Item1)
			lanes.Clear();
		if (lanes.Count == 1 && lanes[0].Item2.Count < 5)
			Handful(lanes[0].Item2.Select(q => (new[] { q.Item1 }, q.Item2)).ToList(), 44, "LoreLies");
		else if (lanes.Count > 0)
			Parts(new LoreData.Part { h = new[] { FargoGuide.T("LoreLies"), FargoGuide.T("LoreLies") } }, lanes, l => w => new WorldLanes(l, seed, w, 36, 104), 340, 424);
		var (like, hate) = Places.Home(key);
		int pylon = Places.Pylon(key);
		if (like.Count + hate.Count > 0)
		{
			var rows = new List<(string, List<(int, string)>)>();
			if (like.Count > 0) rows.Add((FargoGuide.T("LoreLove"), like.Select(n => (-n, (string)null)).ToList()));
			if (hate.Count > 0) rows.Add((FargoGuide.T("LoreHate"), hate.Select(n => (-n, (string)null)).ToList()));
			if (pylon > 0) rows.Add((FargoGuide.T("LorePylon"), new() { (pylon, null) }));
			Head("LoreHome", w => new WorldLanes(rows, seed + 7, w, 33, 100), 320, 372, 424);
		}
		if (Places.Count(key) is { } count)
			Aside(() => Head("LoreNeed", w => new WorldFact(count.item, FargoGuide.T(key == "Graveyard" ? "LoreCountGrave" : "LoreCount", count.need, count.now), seed + 8, w), 212, 240, 280));
		var shop = Places.Shop(key);
		if (shop.Count > 0)
			Aside(() => Handful(shop.Take(18).Select(q => (new[] { q.item }, FargoGuide.T("LoreSells", Lang.GetNPCNameValue(q.npc)))).ToList(), 44, "LoreShop"));
	}
}
