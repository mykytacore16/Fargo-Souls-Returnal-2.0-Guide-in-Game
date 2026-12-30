using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

// Help for the pages about the world: drawings on the subject of an article, where to read on, notes for a page that would stay empty.
internal static partial class Pages
{
	// ---------- drawings ----------
	/// <summary>What is drawn beside an article. Its mood is a chapter taken for the colours, but the drawings of that chapter are about a boss.</summary>
	private static readonly Dictionary<string, string> subjects = new()
	{
		["shimmer"] = "crystal_shard_cave cave_pond diamond agate brilliant star_in_bottle rococo_mirror phial moon_chalice luminite_chunk",
		["modifiers"] = "tinkerer_table hammer anvil sword_simple wooden_longbow gem_staff open_spellbook chain_flail coin_piles cross_necklace ring",
		["fishing"] = "triple_line_rod fishing_creel bait_can fishing_dock fishing_crate trout bass swordfish goldfish flounder crab starfish earthworm",
		["sky"] = "storm_cloud weather_balloon cloud_in_bottle moon crescent_moon telescope observatory sundial star lantern party_balloons snowflake",
		["modes"] = "diving_helmet storm_cloud stalactites sword studded_shield_norman boss_loot_bag hourglass mutant_pact_scroll",
		["sites"] = "spilling_chest pyramid_in_dunes floating_island tree cabin hives leaning_gravestone compass traveler_backpack minecart",
		["luck"] = "horseshoe_simple coin_piles ladybug clover white_clover dice torch_bundle fallen_star",
		["wires"] = "gear_spur cogwheel spring generator incandescent_lamp vacuum_tube heart_statue dart_trap clamp minecart",
		["liquids"] = "bucket stone_fountain honey_pool lava_fall waterspout cave_pond canteen stalactites",
		["seeds"] = "tankard hives party_balloons soup_bowl dart_trap hellstone_chunk globe acorn compass_card",
		// places without a boss of their own
		["caves"] = "stalactites crystal_shard_cave pickaxe_in_rock mining_helmet cobalt_ore_vein minecart lantern bat cave_pond agate torch_bundle",
		// effects
		["fire"] = "fire_orb stone_campfire hellstone_chunk lava_fall torch_bundle flame_pillar cresset candlestick fireblossom lava_volcano",
		["cold"] = "snowflake ice_spike_row stalactites snow_globe plain_snowman polar_bear evergreen snowball_pyramid snowed_boulder penguin",
		["poison"] = "snake cobra_african_ spider scorpion nettle poison_ivy hornet nest_wasp belladonna nightshades toadstool phial",
		["harm"] = "mortar herb_bundle phial corked_potion crossbones skull_book hourglass cobweb forceps heart_shape crimson_heart",
		["foe"] = "target_reticle arrow_quiver spear sword_simple dagger bullet_cartridges wooden_longbow chain_flail coiled_whip",
		["pet"] = "dog cat_sitting owl rabbit frog fox parrot duck raven_standing lantern",
	};

	/// <param name="marks">Small marks go with it too, their list is in Doodles.cs.</param>
	private static void Subject(string about, bool marks = true)
	{
		if (!subjects.TryGetValue(about, out string own))
			return;
		theme0 = own.Split(' ').Select(n => "Pen/d_" + n).OrderBy(_ => rng.Next()).ToList();
		if (marks)
			scrawl = "art_" + about;
	}

	/// <summary>What is drawn beside an effect. The place it comes from gives only the colours here too.</summary>
	private static string Matter(int buff) => Effects.Mood(buff) switch
	{
		"wof" => "fire", "deer" => "cold", "plant" => "poison", "skel" or "ev_blood" => "harm", "eye" => "foe", "start" => "pet", _ => "",
	};

	// ---------- where to read on ----------
	/// <summary>Articles and chapters that are close to an article.</summary>
	private static readonly Dictionary<string, string> onward = new()
	{
		["shimmer"] = "luck liquids sites", ["modifiers"] = "g_gear g_farm", ["fishing"] = "luck liquids ev_blood", ["sky"] = "ev_blood luck g_farm", ["modes"] = "seeds g_arena g_gear",
		["sites"] = "fishing wires spread shimmer", ["luck"] = "shimmer fishing sky", ["spread"] = "g_build g_farm hm", ["wires"] = "g_farm g_arena liquids", ["liquids"] = "shimmer fishing wires", ["seeds"] = "modes sites",
	};
	/// <summary>Key of an article, of a chapter or of a place. What has no page is left out later.</summary>
	private static IEnumerable<(int page, int chapter)> Roads(string keys) => keys.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(k => global::FargoGuide.Lore.Page(k) is > 0 and var page ? (page, -1) : GuideData.Chapters.FindIndex(c => c.k == k) is >= 0 and var chapter ? (0, chapter) : (Wild.Page(Wild.Called(k)), -1));
	private static IEnumerable<(int page, int chapter)> Onward(string article) => Roads(onward.GetValueOrDefault(article, ""));

	/// <summary>Articles and chapters that say more about an effect.</summary>
	private static IEnumerable<(int page, int chapter)> Onward(int buff) => Roads(buff switch
	{
		BuffID.Lucky => "luck ",
		BuffID.Fishing or BuffID.Sonar or BuffID.Crate => "fishing ",
		BuffID.Gills or BuffID.ObsidianSkin or BuffID.WaterWalking or BuffID.Flipper or BuffID.Merfolk or BuffID.Wet or BuffID.Honey => "liquids ",
		BuffID.Shimmer => "shimmer ",
		BuffID.BiomeSight => "spread ",
		_ => "",
	} + Effects.Kind(buff) switch
	{
		"Harm" or "Fargo" => "g_buffs modes",
		"Drink" or "Flask" or "Food" or "Camp" => "g_buffs g_arena",
		"Foe" or "Gear" or "Souls" or "Cool" or "Minion" => "g_gear modifiers",
		"Call" => "g_farm",
		_ => "",
	});

	/// <summary>Places that lie beside each other or are much alike.</summary>
	private static readonly string[] near =
	{
		"Surface Underground Sky", "Underground Caverns Surface", "Caverns Granite Marble SpiderNest", "Granite Marble Caverns", "Marble Granite Caverns", "SpiderNest Caverns Marble", "Sky Surface Ocean", "Ocean Surface Desert",
		"Desert UndergroundDesert Ocean", "UndergroundDesert Desert Caverns", "Snow UndergroundSnow Surface", "UndergroundSnow Snow Caverns", "Jungle UndergroundJungle", "UndergroundJungle Jungle TheTemple", "TheTemple UndergroundJungle", "TheDungeon Caverns TheUnderworld", "TheUnderworld Caverns TheDungeon",
		"TheCorruption UndergroundCorruption Crimson", "UndergroundCorruption TheCorruption UndergroundCrimson", "Crimson UndergroundCrimson TheCorruption", "UndergroundCrimson Crimson UndergroundCorruption", "TheHallow UndergroundHallow", "UndergroundHallow TheHallow Caverns",
		"SurfaceMushroom UndergroundMushroom", "UndergroundMushroom SurfaceMushroom Caverns", "Graveyard Surface",
		"CorruptDesert Desert CorruptUndergroundDesert TheCorruption", "CrimsonDesert Desert CrimsonUndergroundDesert Crimson", "HallowDesert Desert HallowUndergroundDesert TheHallow", "CorruptUndergroundDesert UndergroundDesert CorruptDesert", "CrimsonUndergroundDesert UndergroundDesert CrimsonDesert", "HallowUndergroundDesert UndergroundDesert HallowDesert",
		"CorruptIce UndergroundSnow UndergroundCorruption", "CrimsonIce UndergroundSnow UndergroundCrimson", "HallowIce UndergroundSnow UndergroundHallow",
		"SolarPillar VortexPillar NebulaPillar StardustPillar", "VortexPillar NebulaPillar StardustPillar SolarPillar", "NebulaPillar StardustPillar SolarPillar VortexPillar", "StardustPillar SolarPillar VortexPillar NebulaPillar",
		"Events.BloodMoon Events.Eclipse", "Events.Eclipse Events.BloodMoon", "Invasions.PumpkinMoon Invasions.FrostMoon", "Invasions.FrostMoon Invasions.PumpkinMoon", "Events.Halloween Events.Christmas", "Events.Christmas Events.Halloween", "Invasions.Goblins Invasions.Pirates", "Invasions.Pirates Invasions.Goblins Invasions.Martian", "Invasions.Martian Invasions.Pirates",
	};

	/// <summary>Other places, articles and chapters that say more about a place.</summary>
	private static IEnumerable<(int page, int chapter)> OnwardFrom(string place)
	{
		if (Places.Key(place) is not { } key)
			return Roads("sites");
		var land = LoreData.All.land[key];
		bool evil = key.Contains("Corrupt") || key.Contains("Crimson") || key.Contains("Hallow"), happens = key.StartsWith("Events.") || key.StartsWith("Invasions.");
		string beside = near.FirstOrDefault(l => l.StartsWith(key + " "));
		return Roads(string.Join(" ", beside?[(key.Length + 1)..], evil ? "spread" : null, happens ? "sky" : null, key switch
		{
			"Sky" => "sky", "TheDungeon" or "TheTemple" => "wires", "TheUnderworld" => "liquids", "Graveyard" => "g_home", "Jungle" or "UndergroundJungle" => "g_farm", _ => null,
		}, land.fish is { Length: > 0 } ? "fishing" : null, happens ? null : "sites"));
	}

	// ---------- the facing page ----------
	/// <summary>The facing page would stay empty: this note opens it.</summary>
	private static void Facing(string key, Func<float, Block> make, float[] widths, bool small = false)
	{
		New(0);
		dense = false;
		last = Vector2.Zero;
		Head(key, small, make, widths);
		dense = true;
	}

	/// <summary>Notes about the place itself. Between the shelves of creatures they would read as notes about them, so these pages count as full.</summary>
	private static void Aside(Action put)
	{
		// a small place fits on one spread, there everything may stand where it finds room
		var herds = pages.Count < 3 ? new() : Enumerable.Range(0, pages.Count).Where(i => pages[i].Blocks.Any(q => q.b is Herd)).Select(i => (i, page: pages[i])).ToList();
		foreach (var (i, _) in herds)
		{
			pages[i] = new Page();
			pages[i].Sheet.Mark(0, 0, Page.Width, Page.Height);
		}
		sheet = pages[^1].Sheet;
		put();
		foreach (var (i, page) in herds)
			pages[i] = page;
		sheet = pages[^1].Sheet;
	}

	/// <summary>A collection with its title. A few things need no place of their own, a line of them fits under other notes.</summary>
	private static void Handful(List<(int[] t, string note)> cells, float size, string key)
	{
		if (cells.Count > 4)
		{
			Heap(cells, size, key);
			return;
		}
		int seed = note++;
		Place(w => new WorldLanes(new[] { (FargoGuide.T(key), cells.Select(q => (q.t[0], q.note)).ToList()) }, seed, w, 38, 144), 330, 372);
	}

	/// <summary>A collection goes on right under its first part and at the same edge, or on the next page, but never before its beginning.</summary>
	private static void Below(Func<float, Block> make, float[] widths)
	{
		var b = make(widths.Max());
		var (over, x, y) = pages[^1].Blocks[^1];
		for (float gap = 6; gap < 16 && x == last.X && over is Titled or Stock; gap += 2)
			if (sheet.Free(x, y + over.H + gap, b.W, b.H))
			{
				last = new Vector2(x, y + over.H + gap);
				Put(b, last.X, last.Y);
				b.Occupy(sheet, last.X, last.Y);
				return;
			}
		dense = false;
		Place(make, widths);
		dense = true;
	}

	private static Dictionary<string, List<int>> sorts;
	/// <summary>Effects of the same kind that stand around this one in the list of all effects.</summary>
	private static List<int> Beside(int buff)
	{
		sorts ??= Effects.Groups().ToDictionary(g => g.kind, g => g.l);
		if (!sorts.TryGetValue(Effects.Kind(buff), out var l))
			return new();
		int at = l.FindIndex(b => Effects.Name(b) == Effects.Name(buff));
		return l.Skip(Math.Clamp(at - 4, 0, Math.Max(0, l.Count - 9))).Take(9).Where(b => Effects.Name(b) != Effects.Name(buff)).ToList();
	}

	// ---------- the words of the game ----------
	/// <summary>"His blows poison", "before this win": outside of its chapter nobody knows who or what is meant.</summary>
	private static readonly Regex loose = new(@"^(Вечность: |В Вечности,? |В режиме Вечность )?(\p{Lu}?\p{Ll}* ?)?[\p{Ll}\d%, ]{0,34}\b(он|она|они|его|её|него|неё|ней|нему|нём|ему|им)\b|\bэто(й победы|го боя|м бою)\b|за первую победу|^После первой победы|^(Eternity: |In Eternity( Mode)?,? )?(\p{Lu}?\p{Ll}* ?)?[\p{Ll}\d%, ]{0,34}\b(he|she|his|her|him|it|its|they|them)\b|\bthis (win|fight|battle)\b|the first win drops|^After the first (win|victory)", RegexOptions.Compiled);

	private static readonly Regex figures = new(@"\d+", RegexOptions.Compiled), letters = new(@"\p{L}{4,}", RegexOptions.Compiled);

	/// <summary>
	/// What is written by hand about a thing, and what the game adds to it. Jokes explain nothing, and beside our own words only new numbers are news.
	/// Things of the mods do several things at once: a line about something we did not mention stays too.
	/// </summary>
	private static (string what, List<string> tip) News(int type, About told)
	{
		var tip = Info.Tooltip(type).Where(q => q[0] is not ('«' or '"' or '“' or '\'')).Select(Button).ToList();
		if (told?.a == null)
			return (null, tip);
		string what = Lesson.In(told.a);
		var said = letters.Matches(what + " " + string.Join(" ", (told.n ?? Array.Empty<string[]>()).Select(Lesson.In))).Select(Stem).ToHashSet();
		bool New(string line)
		{
			if (figures.Matches(line).Any(m => !Regex.IsMatch(what, @"(?<!\d)" + m.Value + @"(?!\d)")))
				return true;
			var words = letters.Matches(line).Select(Stem).ToList();
			return type >= ItemID.Count && words.Count > 3 && words.Count(said.Contains) * 2 < words.Count;
		}
		tip = tip.Where(New).ToList();
		// a few words do not need a title of their own
		if (tip.Count == 0 || Fargo.Spelled(type) || tip.Sum(q => q.Length) > 70)
			return (what, tip);
		return (Fargo.Dot(what) + " " + string.Join(" ", tip.Select(Fargo.Dot)), new());
	}
	private static string Stem(Match m) => m.Value.ToLowerInvariant() is var w && w.Length > 5 ? w[..5] : w;
	/// <summary>The game puts the name of a key into a sentence as it is: "press Click of the right key of the mouse".</summary>
	private static string Button(string line) => line.Replace(" Щелчок правой клавиши мыши", " правую кнопку мыши").Replace(" Щелчок левой клавиши мыши", " левую кнопку мыши");
}
