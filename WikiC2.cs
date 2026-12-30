using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Drawings that suit one creature: things of its trade, its night or its cave. The place alone would give the same drawings to everybody who lives there.</summary>
internal static class Belongings
{
	private const string meadow = "rabbit squirrel_sitting tree oak squirrel mushroom owl acorn sunflower duck butterfly cabin frog snail elm_leaf toadstool grasshopper ladybug bluebird cardinal daisy dandelion nest_bird earthworm dragonfly hedgehog living_tree_door white_clover fern",
		rain = "storm_cloud frog snail duck bucket mushroom toadstool earthworm fern bullfrog elm_leaf tree worms waterspout nest_bird oak",
		cave = "bat lantern mole mushroom diamond centipede worms agate beetle earthworm cobweb mining_helmet pickaxe_in_rock ore_minecart stalactites clay_pot life_crystal basalt toadstool spider root grappling_hook snail",
		night = "crescent_moon star owl bat lantern moth_adult wolf moon owlet_moth cobweb crow raven screech_owl leaning_gravestone shovel firefly root crossbones candlestick fungus",
		grave = "leaning_gravestone shovel crow raven crossbones bone_pile lantern crescent_moon cobweb screech_owl bat rib_cage root centipede owl moth_adult chain",
		bones = "bone_pile crossbones rib_cage spine lantern cobweb bat chain spider hanging_cage candlestick mining_helmet pickaxe_in_rock stalactites clay_pot worms";

	/// <summary>Small marks and drawings of the trade of every resident.</summary>
	private static readonly Dictionary<int, (string marks, string pens)> trade = new()
	{
		[NPCID.Guide] = ("contents", "compass inkhorn lantern hourglass canteen top_boot sundial globe compass_card leather_journal traveler_backpack blank_signpost magnifying_glass mountain_path clay_pot_contents oak owl acorn workbench"),
		[NPCID.Merchant] = ("g_farm", "coin_piles market_stall gear_balance packed_trunk barrel basket bucket torch_bundle mining_helmet safe corked_potion clay_pot flying_piggy_bank spilling_chest carafe top_boot rail_track cabin candlestick"),
		[NPCID.Nurse] = ("g_buffs", "heart_shape corked_potion phial flask scissors forceps mortar pestle carafe peppermint sage belladonna foxglove poppy life_crystal beaker teapot soup_bowl alembic"),
		[NPCID.Demolitionist] = ("g_build", "dynamite_bundle grenade_flaming barrel mining_helmet pickaxe_in_rock ore_minecart powder_horn basalt smoke_bomb lantern rail_track torch_bundle mole anvil hammer stalactites chain agate"),
		[NPCID.ArmsDealer] = ("g_arena", "revolver rifle blunderbuss bullet_cartridges ammo_box powder_horn target_reticle derby arrow_quiver wooden_longbow barrel gangsta_fedora weapon_rack packed_trunk safe leather_journal"),
		[NPCID.Dryad] = ("start", "oak elm_leaf acorn fern sunflower daisy dandelion toadstool foxglove white_clover butterfly nest_bird snail hibiscus rose_flower tree herb_planter daybloom moonglow ladybug mushroom squirrel"),
		[NPCID.DyeTrader] = ("k_potion", "hibiscus orchid iris_plant rose_flower chrysanthemum peony passionflower flask phial beaker alembic bronze_cauldron mortar pestle butterfly feather carafe basket poppy gourds"),
		[NPCID.Angler] = ("duke", "triple_line_rod bait_can fishing_dock fishing_crate fishing_creel bass trout perch carp salmon starfish crab pelican anchor bucket coral flying_fish sea_horse worms"),
		[NPCID.BestiaryGirl] = ("start", "squirrel rabbit owl duck cat_sitting dog_sitting frog tortoise hedgehog nest_bird butterfly ladybug snail stag_leaping penguin wolf parrot leather_journal binoculars_illustration mouse"),
		[NPCID.Golfer] = ("start", "golf_flag white_clover daisy dandelion mole oak elm_leaf derby bluebird duck rabbit basket top_boot cloud_in_bottle sunflower grasshopper goblet"),
		[NPCID.WitchDoctor] = ("plant", "bronze_cauldron tripod_cauldron tom_tom blowpipe pitcher_plant venus_flytrap snake frog fern tendril banana beetle feather mortar toucan spider orchid rafflesia nightshades clay_pot"),
		[NPCID.Stylist] = ("devi", "scissors rococo_mirror spider cobweb butterfly peony rose flask phial feather heart_shape ring stool basket ribbon_present swan carafe"),
		[NPCID.DD2Bartender] = ("ev_ooa", "tankard barrel flagon corked_rum_bottle goblet beacon candlestick stool war_table ballista_sentry defender_medal clasped_tome lantern corked_potion castle_gate chandalier pumpkin soup_bowl"),
		[NPCID.Clothier] = ("skel", "scissors derby cosmic_top_hat witch_hat striped_scarf gangsta_fedora ermine_cap packed_trunk top_boot moccasin feather quilt_bed ribbon_horn prince_crown nails rococo_mirror"),
		[NPCID.GoblinTinkerer] = ("g_gear", "cogwheel gear_spur planetary_gear worm_gear hammer anvil tinkerer_table vise clamp screws nails ring sword armor gear_balance weapon_rack rocket_boots caltrope grenade_flaming chain spring nippers workbench"),
		[NPCID.Mechanic] = ("twins", "cogwheel gear_spur planetary_gear worm_gear sprocket spring ball_bearing incandescent_lamp vacuum_tube generator chain nippers screws rail_track gyroscope dart_trap clock clamp vise"),
		[NPCID.PartyGirl] = ("ev_frost", "party_balloons cake_slice gift_sack ribbon_present jingle_bell snare_drum top goblet star chocolate_box bell cherry unicorn butterfly ribbon_horn love_letter cone"),
		[NPCID.Wizard] = ("cult", "crystal_ball open_spellbook gem_staff mana_star star crescent_moon candelabrum hourglass inkhorn owl raven phial alembic rune_wizard_hat incense_burner bell magic_harp bubble_gun"),
		[NPCID.TaxCollector] = ("g_abuse", "coin_piles safe gear_balance pocketwatch inkhorn candlestick derby padlock_simple spectacles leather_journal clock cobweb packed_trunk chain hourglass top_boot flying_piggy_bank"),
		[NPCID.Truffle] = ("king", "mushroom toadstool morel glowing_mushroom_tree fungus snail frog earthworm mole root beetle truffle_worm fern worms"),
		[NPCID.Pirate] = ("ev_pirate", ""),
		[NPCID.Steampunker] = ("destroyer", "steampunk_goggles jetpack cogwheel engine gear_spur planetary_gear worm_gear sprocket pocketwatch clock ship_propeller teleport_pylon generator gyroscope spring screws top_boot binoculars_illustration"),
		[NPCID.Cyborg] = ("ev_martian", "satellite_round vacuum_tube sputnik radio_telescope generator gyroscope ball_bearing hoverboard torpedo naval_mine nuke_cloud probe_drone target_reticle planetary_gear engine screws"),
		[NPCID.Princess] = ("devi", "royal_crown coronet tall_crown royal_throne rose peony heart_shape unicorn butterfly swan dove castle ring brilliant star_crown cake_slice teapot party_balloons"),
		[NPCID.Painter] = ("g_home", "paint_bucket bucket butterfly feather sunflower iris_plant quilt_bed shutter_window stool bench cabin rose_flower inkhorn daisy bluebird clay_pot lantern"),
		[NPCID.SantaClaus] = ("ev_frost", ""),
		[NPCID.OldMan] = ("skel", "padlock_simple chained_portcullis chain lantern skeleton_human dungeon_arch hanging_cage cobweb candlestick skeletron_skull crossbones tower bat dungeon_bookcase gargoyle crescent_moon"),
		[NPCID.TravellingMerchant] = ("contents", "traveler_backpack packed_trunk market_stall top_boot compass lantern canteen coin_piles mountain_path blank_signpost teapot carafe hide_tent camel gear_balance globe stone_campfire barrel"),
		[NPCID.SkeletonMerchant] = ("skel", "lantern torch_bundle skeleton_human coin_piles crescent_moon packed_trunk market_stall bone_pile mining_helmet stalactites bat cobweb clay_pot candlestick gear_balance spider"),
		[NPCID.TownCat] = ("g_home", "cat_sitting siamese_cat mouse goldfish basket fireplace bluebird quilt_bed butterfly worms spring stool perch feather"),
		[NPCID.TownDog] = ("g_home", "dog dog_sitting bone_pile basket fireplace squirrel cat_sitting timber_house duck stag_leaping top_boot rabbit quilt_bed butterfly"),
		[NPCID.TownBunny] = ("start", "rabbit white_clover daisy dandelion sunflower basket acorn mushroom fern butterfly snail elm_leaf cabin nest_bird toadstool"),
	};
	private static readonly Dictionary<string, (string marks, string pens)> guests = new()
	{
		["Fargowiltas/Squirrel"] = ("trojan", "squirrel_sitting squirrel acorn oak tree elm_leaf hollow_stump living_tree_door nest_bird mushroom chipmunk squirrel_coat_shield toadstool woodpecker cone"),
		["Fargowiltas/LumberJack"] = ("trojan", "ax oak tree saw_handsaw plank_stack hollow_stump evergreen hatchet cabin acorn woodpecker squirrel workbench cone elm_leaf timber_house owl apple"),
		["Fargowiltas/Deviantt"] = ("devi", ""), ["Fargowiltas/Mutant"] = ("mutant", ""), ["Fargowiltas/Abominationn"] = ("abom", ""),
	};

	/// <summary>The same for a place: a meteorite has the colours of the Martians, but nothing else of them.</summary>
	public static (string marks, List<string> pens) At(string key, string theme) => key == "Meteor" ? ("eri", Pens("meteorite_crater cracked_meteor star crescent_moon basalt globe observatory moon pickaxe_in_rock"))
		: key is "SurfaceMushroom" or "UndergroundMushroom" ? ("start", Pens("mushroom toadstool puffball morel glowing_mushroom_tree fungus snail frog root beetle truffle_worm fern worms mole earthworm spider"))
		: theme == "g_build" ? ("skel", Pens(cave)) : (theme, Art.Of(theme).o.ToList());

	private static List<string> Pens(string l) => l.Split(' ').Select(n => "Pen/d_" + n).Where(Art.Has).ToList();

	/// <summary>Which small marks and drawings suit a creature.</summary>
	/// <param name="theme">Chapter whose colours its page has: that is the place it lives in.</param>
	public static (string marks, List<string> pens) Of(int npc, NPC s, string theme)
	{
		if (trade.TryGetValue(npc, out var t) || npc >= NPCID.Count && guests.TryGetValue(NPCLoader.GetNPC(npc).FullName, out t))
			return (t.marks, t.pens.Length > 0 ? Pens(t.pens) : Art.Of(t.marks).o.ToList());
		if (NPCID.Sets.IsTownSlime[npc] || s.aiStyle == NPCAIStyleID.Slime && theme is "start" or "g_build")
			return ("ev_slime", Art.Of("ev_slime").o.ToList());
		if (s.townNPC)
			return ("g_home", Art.Of("g_home").o.ToList());
		if (theme is "start" or "g_build" or "eye")
		{
			if (NPCID.Sets.Zombies[npc])
				return ("ev_blood", Pens(grave));
			if (NPCID.Sets.Skeletons[npc])
				return ("skel", Pens(bones));
			if (theme == "g_build")
				return ("skel", Pens(cave));
			// those who come at night are not met among daisies
			if (theme == "eye" || s.damage > 0 && Wild.Called("Times.NightTime") is { } dusk && Wild.When(npc).Contains(dusk))
				return ("eye", Pens(night));
			return (theme, Pens(Wild.Called("Events.Rain") is { } wet && Wild.When(npc).Contains(wet) ? rain : meadow));
		}
		return (theme, Art.Of(theme).o.ToList());
	}
}

internal static partial class Book
{
	private static Texture2D halo;
	/// <summary>Light around a creature that shines at night, in the same large dots as the photo.</summary>
	public static void Halo(float cx, float cy, float r, Color c)
	{
		const int n = 26;
		if (halo == null || halo.IsDisposed)
		{
			var px = new Color[n * n];
			for (int i = 0; i < px.Length; i++)
			{
				float d = Vector2.Distance(new Vector2(i % n, i / n), new Vector2((n - 1) / 2f)) / (n / 2f), a = MathF.Pow(Math.Clamp(1 - d, 0, 1), 1.6f);
				px[i] = new Color(a, a, a, a);
			}
			halo = new Texture2D(Main.graphics.GraphicsDevice, n, n);
			halo.SetData(px);
		}
		Fill(halo, cx - r, cy - r, r * 2, r * 2, c);
	}
}

internal static partial class Pages
{
	// ---------- what goes on never stands before its beginning ----------
	/// <summary>Notes look for a free place from this page on, on that page not higher than this.</summary>
	private static int after;
	private static float below;
	/// <summary>Page of the block that was put down last.</summary>
	private static int where;
	private static void Below() => (after, below) = (Math.Max(0, where), last.Y);
	private static void Anywhere() => (after, below, where) = (0, 0, 0);

	/// <summary>
	/// The prey stands together under its own title: a helmet that hangs under "Does not work" is read wrongly.
	/// As many notes as find a place on an open page go there, the others follow under a title of their own.
	/// </summary>
	private static void Prey(List<(Entry e, Drop d, bool ev)> l)
	{
		int seed = note;
		note += l.Count;
		for (int i = 0; i < l.Count;)
		{
			int from = i, rest = l.Count - i;
			string title = i == 0 ? "BeastDrops" : "BeastMore";
			(Func<float, Block> make, float[] widths) Notes(int n)
			{
				var made = Enumerable.Range(from, n).Select(k => Once(q => new ItemNote(l[k].e.Type, q, seed + k, false, l[k].d, l[k].ev))).ToList();
				return n == 1 ? (made[0], new[] { 186f, 204, 212, 236 }) : (Once(w => new Grid(made, w)), n < 4 ? new[] { 424f, 208 } : new[] { 424f });
			}
			int most = Math.Min(6, rest);
			while (most > 1 && Notes(most).make(424).H > 400)
				most--;
			int took = 0, look = rng.Next(1000);
			for (int n = most; n > 0 && took == 0; n--)
			{
				// one note alone would need the title once more
				if (rest - n == 1 && n > 2 || n == 1 && rest > 1)
					continue;
				var (make, widths) = Notes(n);
				if (Tuck(Once(w => new Titled(new Heading(FargoGuide.T(title), .44f, look, Math.Clamp(w + 46, 236, 420)), make(w), look)), widths))
					took = n;
			}
			if (took == 0)
			{
				took = rest - most == 1 && most > 2 ? most - 1 : most;
				var (make, widths) = Notes(took);
				Head(title, make, widths);
			}
			Below();
			i += took;
		}
	}

	private static readonly (string own, string say)[] hours =
	{
		("Day", @"\bдн[её]м\b|\bпо утрам\b|\bby day\b|\bdaytime\b"), ("Night", @"\bноч|\bnight"), ("Rain", @"\bдожд|\brain"), ("Wind", @"\bвет(ер|р)|\bwind"), ("Sand", @"\bбур[яиюе]|\bsandstorm"), ("Snow", @"\bметел|\bblizzard"),
	};
	/// <summary>The words written by hand already say at what time it comes.</summary>
	private static bool Tells(string say, List<string> times) => say != null && times.All(t => hours.Any(h => FargoGuide.T("Beast2At" + h.own) == Moment(t) && Regex.IsMatch(say, h.say, RegexOptions.IgnoreCase)));

	/// <summary>Things that only fall while Tim's Concoction is worn: they say nothing about the creature itself.</summary>
	private static bool Brewed(Drop d) => d.When.Contains(FargoGuide.Russian ? "Смесь Тима" : "Tim's Concoction");

	/// <summary>Weapons of the last chapters are made of it: such a thing is worth its own note.</summary>
	private static bool Precious(int type) => GuideData.AllUses(type).Any(u => ContentSamples.ItemsByType[u] is { damage: > 0 } w && w.rare >= ItemRarityID.Lime);

	// ---------- where to read on ----------
	/// <summary>Articles by their keys, chapters with @ before them.</summary>
	private static IEnumerable<(int page, int chapter)> Next(params string[] keys) => keys.Where(k => k != null).Select(k => k[0] == '@' ? (0, GuideData.Chapters.FindIndex(c => c.k == k[1..])) : (global::FargoGuide.Lore.Page(k), -1)).Where(q => q.Item1 != 0 || q.Item2 >= 0);

	private static IEnumerable<(int page, int chapter)> Around(string place)
	{
		string key = Places.Key(place) ?? "";
		bool evil = key.Contains("Corrupt") || key.Contains("Crimson") || key.Contains("Hallow"), deep = key.Contains("Underground") || key is "Caverns" or "Granite" or "Marble" or "SpiderNest";
		return key.StartsWith("Events.") || key.StartsWith("Invasions.") ? Next("@g_arena", "@g_gear", "sky")
			: Next(evil ? "spread" : null, key == "Ocean" ? "fishing" : null, key is "Sky" or "Meteor" or "Surface" or "Desert" ? "sky" : null, key == "Graveyard" ? "luck" : null, "sites", deep ? "@g_build" : null, "@g_farm");
	}

	/// <summary>Articles and chapters about things close to the subject of this one.</summary>
	private static IEnumerable<(int page, int chapter)> Beside(string article) => article switch
	{
		"shimmer" => Next("liquids", "luck", "@g_farm"),
		"modifiers" => Next("@g_gear", "luck", "modes"),
		"fishing" => Next("liquids", "luck", "@g_farm"),
		"sky" => Next("luck", "sites", "fishing"),
		"modes" => Next("seeds", "@g_arena", "@g_gear"),
		"sites" => Next("shimmer", "sky", "@g_build"),
		"luck" => Next("shimmer", "fishing", "@g_farm"),
		"spread" => Next("@g_build", "sites", "@g_farm"),
		"wires" => Next("@g_build", "@g_farm", "liquids"),
		"liquids" => Next("shimmer", "fishing", "@g_build"),
		"seeds" => Next("modes", "sites", "shimmer"),
		_ => Next("@g_farm", "@g_gear"),
	};

	/// <summary>Only a few words are left for the last spread. Laid out in another way, they often find a place on the pages before it.</summary>
	private static bool Loose() => pages.Count > 2 && pages.Count % 2 == 1 ? Said(pages[^1]) < .24f : pages.Count > 2 && Said(pages[^1]) + Said(pages[^2]) < .24f;
}
