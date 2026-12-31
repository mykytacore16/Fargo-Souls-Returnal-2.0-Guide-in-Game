using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Small drawings in free corners, on the subject of the chapter. All of them are drawn by hand in Assets/doodles.json;
/// every time one is used it gets its own angle, side, size and pressure of the pen, so no two marks in the book are the same.
/// </summary>
internal class Doodle : Block
{
	/// <summary>a: width to height, r: how far it may be turned, s: strokes as [width, x, y, x, y, ...] in a box from 0 to 1.</summary>
	private class Sketched { public float a; public string r; public float[][] s; }
	private static Dictionary<string, Sketched> all;

	public static void Load(Mod mod) => all = JsonSerializer.Deserialize<Dictionary<string, Sketched>>(mod.GetFileBytes("Assets/doodles.json"), new JsonSerializerOptions { IncludeFields = true });

	private readonly Color ink;
	private readonly Quill.Drawn drawn;
	private readonly Book.Pose pose;

	/// <summary>The turned drawing with its strokes lies inside W and H, and neither of them is larger than the size.</summary>
	public Doodle(string kind, float size, int seed)
	{
		var r = new Random(kind.Aggregate(seed * 7919 + 17, (h, ch) => unchecked(h * 31 + ch)));
		float R(float from, float to) => from + (to - from) * (float)r.NextDouble();
		ink = Color.Lerp(Book.Ink, Book.Accent, R(.24f, .46f)) * R(.80f, .95f);
		W = H = size;
		if (all == null)
			Load(ModContent.GetInstance<FargoGuide>());
		if (!all.TryGetValue(kind, out var d))
			return;
		// a bone or a leaf may lie in any way, a fish leans a little, a house stands
		float turn = d.r == "any" ? R(-MathF.PI, MathF.PI) : d.r == "lean" ? R(-.62f, .62f) : R(-.25f, .25f), c = MathF.Cos(turn), n = MathF.Sin(turn);
		float w = Math.Min(d.a, 1) * (r.Next(2) == 0 ? -1 : 1) * R(.94f, 1.06f), h = Math.Min(1 / d.a, 1) * R(.94f, 1.06f);
		var raw = d.s.Select(l =>
		{
			var p = new Vector2[l.Length / 2];
			for (int i = 0; i < p.Length; i++)
			{
				float x = (l[1 + i * 2] - .5f) * w, y = (l[2 + i * 2] - .5f) * h;
				p[i] = new Vector2(x * c - y * n, x * n + y * c);
			}
			return p;
		}).ToArray();
		Vector2 lo = new(raw.Min(p => p.Min(q => q.X)), raw.Min(p => p.Min(q => q.Y))), hi = new(raw.Max(p => p.Max(q => q.X)), raw.Max(p => p.Max(q => q.Y)));
		// the pen is a little wider than the line it follows
		const float edge = 1.6f;
		float side = Math.Max(size * R(.76f, 1), Math.Min(size, 54)) - edge * 2, k = side / Math.Max(hi.X - lo.X, hi.Y - lo.Y), pen = R(.92f, 1.06f);
		W = (hi.X - lo.X) * k + edge * 2;
		H = (hi.Y - lo.Y) * k + edge * 2;
		drawn = new Quill.Drawn { A = W / H, S = raw.Select((p, i) => new Quill.Stroke { w = d.s[i][0] > 2.6f ? d.s[i][0] * .8f : d.s[i][0] >= 1.5f ? 1 : .84f, x = p.Select(q => ((q.X - lo.X) * k + edge) / W).ToArray(), y = p.Select(q => ((q.Y - lo.Y) * k + edge) / H).ToArray() }).ToArray() };
		pose = new Book.Pose("~" + kind, W, H, false, seed, 0, 1.15f * pen);
	}

	public override void Soon() => Book.SketchedSoon(pose, drawn);
	public override void Draw(float x, float y) => Book.Sketched(pose, x, y, ink, drawn);

	private static readonly Dictionary<string, string[]> of = new();
	/// <summary>Names of all drawings that suit a chapter, a page of the handbook or a kind of items.</summary>
	public static string[] Of(string theme)
	{
		if (all == null)
			Load(ModContent.GetInstance<FargoGuide>());
		if (theme == null || !themes.ContainsKey(theme))
			theme = "contents";
		if (!of.TryGetValue(theme, out var l))
			of[theme] = l = themes[theme].Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(all.ContainsKey).ToArray();
		return l;
	}

	private static readonly Dictionary<string, string> themes = new()
	{
		// the way through the game
		["start"] = "leaf_oak sprout mush_fly acorn tree_oak snail leaf_eaten twig stump flower_daisy clover leaf_willow oak_twig samara mush_pair pinecone hut pebbles pine",
		["trojan"] = "stump leaf_oak acorn oak_twig axe tree_oak root gear_broken pinecone twig leaf_curl saw mush_shelf samara leaf_eaten screw",
		["king"] = "crown slime drop_one crown_small slime_hang puddle drop_splash bubbles drop_drip mush_pair sword_chipped drop_trail coins flower_bell boil",
		["eye"] = "eye_open moon_crescent eye_veined star_dipper eye_slit moon_full star_five eye_stalk moon_cloud star_spark drop_trail fang moon_phases eye_many star_fall",
		["coffin"] = "ankh scarab pyramid sun_desert eye_horus palm vase coffin snake cactus scorpion bone_long hourglass scroll skull_half",
		["eater"] = "worm thorn_branch worm_big maw root mush_shelf thorn_ring eye_stalk leaf_eaten bone_spine tree_dead fang mush_inkcap slime_hang flower_wilt",
		["brain"] = "brain heart_organ drop_one vein drop_drip eye_veined drop_trail jaw fang puddle eye_many bone_ribs drop_splash claw",
		["bee"] = "bee honeycomb hive flower_daisy honey_pot dipper sunflower poppy flower_bell drop_drip clover pansy vine dandelion flower_tulip",
		["deer"] = "antlers snow_star pine_snow tracks_deer snow_fern icicles tree_dead snow_plate skull_horn moon_cloud holly campfire twig snowballs axe tracks_claw pine tracks_paw",
		["skel"] = "skull_half key_old chain candle_stub book_closed bone_cross web_corner shackle bone_ribs books skull_side candle_three spider key_ring grate bone_long padlock bone_spine",
		["devi"] = "heart_ink potion_heart flower_rose hearts_two heart_pierced perfume ribbon wing_bat potion_round butterfly heart_broken candle_new ring key_heart star_spark",
		["wof"] = "flame_big fang lava chain jaw trident volcano skull_horn ember claw maw eye_veined chain_broken flame_wisp heart_organ torch boil",
		["hm"] = "crystal_cluster pickaxe altar star_spark warhammer crystal_one rainbow ore gem_cut wing_fairy sword_stuck geode crystal_broken prism star_cluster",
		["qslime"] = "crystal_cluster crown_small slime crystal_one gem_drop wing_fairy star_spark bubbles crown drop_splash gem_cut slime_hang crystal_broken star_cluster",
		["baron"] = "fin anchor bubbles fish_puffer shell_spiral wave_crest seaweed hook bone_fish coral jellyfish gauge fish_angler starfish wheel_ship crab",
		["twins"] = "eye_lens gear_big eye_open bulb screw wrench gear_pair bolt_light eye_slit coil flame_wisp nut magnet eye_veined plug",
		["destroyer"] = "gear_pair worm_big saw_round screw drill bone_spine bolt_light nut gear_broken bulb wrench magnet coil gauge",
		["prime"] = "gear_big saw_round skull_side wrench bone_cross cannon bolt_light nut skull_half gear_broken screw chain bomb coil jaw",
		["life"] = "feather_quill sun_cloud wing_bird crystal_one pyramid feather_pair star_spark feather_down cloud_puff rainbow gem_drop feather_peacock star_compass crystal_cluster star_five",
		["plant"] = "flytrap vine flower_rose leaf_fern thorn_branch flower_lotus pea_pod flower_bud leaf_ivy flower_tulip root snail leaf_ginkgo thorn_ring dragonfly leaf_monstera samara",
		["golem"] = "temple stone_sun bricks tablet pillar torch gear_big spike_ball lever rune_stone sun_cloud cairn stone_moss vine key_old",
		["betsy"] = "egg_scaled flame_big scales claw wing_dragon eye_slit fang ember egg_cracked shield_kite barrel skull_horn crossbow torch wing_bat",
		["empress"] = "butterfly prism wing_fairy pansy moth star_spark butterfly_side rainbow cocoon flower_lotus dragonfly crystal_one star_cluster sun_cloud feather_peacock flower_bud flower_daisy",
		["duke"] = "wave_crest shell_scallop fin bubbles starfish crab seahorse anchor fish_trout wave_lines shell_conch squid mush_thin bobber drop_splash",
		["cult"] = "moon_crescent rune_circle candle_three star_orion scroll hourglass moon_phases tablet eclipse candle_stub rune_stone book_open star_dipper altar snow_plate",
		["ml"] = "tentacle eye_many moon_full star_orion squid eye_open eclipse galaxy star_dipper orbit eye_stalk heart_organ star_fall planet_moon rune_circle",
		["champ"] = "shield_kite sword_broad banner_long laurel shield_round axe trophy spear sword_stuck mace horn banner_torn sabre warhammer star_five",
		["eri"] = "planet_ring comet galaxy star_orion telescope planet_spot star_fall orbit meteor star_cluster planet_moon star_dipper moon_phases star_compass",
		["abom"] = "scythe pumpkin leaf_curl raven bat leaf_maple hat_witch pumpkin_vine tree_dead wheat lantern leaf_oak web_corner snow_star mush_pair moon_cloud flower_wilt",
		["mutant"] = "fin eye_open brain star_spark tentacle eye_many squid star_fall wing_bat orb sword_stuck galaxy eclipse spear eye_stalk skull_side",
		// events
		["ev_blood"] = "moon_cloud drop_trail bone_long drop_drip hook skull_half moon_full puddle eye_veined fang drop_one bone_cross bat claw tracks_claw boil",
		["ev_slime"] = "slime drop_splash bubbles slime_hang puddle drop_one crown_small umbrella drop_drip mush_thin drop_rain drop_trail leaf_willow bucket",
		["ev_goblin"] = "spike_ball tent sword_chipped drum shield_round axe torch arrows horn dagger banner_torn bow campfire spear",
		["ev_ooa"] = "crystal_one shield_tower crossbow barrel banner_long mug star_cluster gem_cut horn sword_broad egg_scaled book_spell staff bomb",
		["ev_legion"] = "hat_top gift snow_star candy_cane snowballs pine_snow carrot holly icicles snow_plate bell bauble snow_fern bomb sled stocking pine tracks_paw",
		["ev_pirate"] = "ship tricorne chest map anchor coins spyglass sabre wheel_ship cannon barrel skull_half flintlock palm compass bone_cross",
		["ev_eclipse"] = "eclipse eye_slit moth fang bat wing_bat saw claw sun_cloud web_round skull_side eye_open axe moon_phases tracks_claw",
		["ev_pumpkin"] = "pumpkin hat_witch bat leaf_maple web_corner moon_crescent raven candle_stub pumpkin_vine tree_dead spider lantern scythe mush_inkcap leaf_curl flower_wilt",
		["ev_frost"] = "snow_plate bell gift holly pine_snow bauble icicles candy_cane snow_star horn ribbon snow_fern candle_new antlers star_five sled stocking pine flower_bud",
		["ev_martian"] = "saucer raygun antenna planet_ring orbit bolt_light comet chip star_cluster coil planet_moon eye_lens galaxy bulb star_dipper",
		["ev_lunar"] = "pillar star_orion moon_phases eclipse comet star_cluster galaxy moon_crescent rune_circle planet_spot star_spark star_fall sun_cloud tentacle",
		["contents"] = "book_open quill_ink key_old map star_compass leaf_ivy candle_new magnifier feather_quill compass scroll books hourglass leaf_ginkgo acorn watch",
		// the handbook
		["g_arena"] = "campfire banner_long sword_stuck lantern shield_round star_five torch heart_ink ladder horn trophy mace laurel sunflower",
		["g_buffs"] = "potion_round mug bread potion_tall cauldron mortar cheese clover carrot potion_flask apple heart_ink candle_new leaf_willow mush_fly",
		["g_craft"] = "anvil hammer tinkerer_table vise clamp gem_cut ring amulet crystal_one planetary_gear screws orb",
		["g_gear"] = "sword_broad helmet shield_kite boots ring breastplate bow amulet staff axe arrows orb horseshoe dagger",
		["g_build"] = "hammer_nail bricks saw ladder dividers pebbles hut screw key_ring wrench bucket stone_moss chair pickaxe",
		["g_home"] = "house window chair key_heart flowerpot candle_new mug chest bell books watch lantern bread hut",
		["g_fight"] = "wing_bat bird feather star_five comet cloud arrows shield_round heart_ink hourglass spyglass kite horseshoe laurel",
		["g_house"] = "house hut hammer_nail bricks saw ladder window chair flowerpot leaf_ivy stone_moss lantern key_ring tree_dead mush_fly",
		["g_shop"] = "coins chest ring potion_flask gift key_old books scroll bell mug lantern feather_quill amulet boots",
		["g_money"] = "coins chest padlock key_ring ring dice heart_ink star_five bag_coins scroll spyglass horn map",
		["g_farm"] = "wheat watering_can sickle basket sprout pumpkin_vine bear_trap apple pea_pod rod carrot sunflower snail coins bone_long",
		["g_abuse"] = "lever gear_pair dice magnifier bolt_light padlock coil coins plug chip bear_trap mirror key_broken bulb screw",
		// articles about the world
		["art_shimmer"] = "crystal_cluster gem_cut drop_splash star_spark puddle crystal_one gem_drop geode star_five drop_one",
		["art_modifiers"] = "hammer_nail axe bow wand staff shield_kite sword_chipped coins whip dagger ring",
		["art_fishing"] = "hook bobber rod fish_trout fish_puffer wave_lines starfish bubbles bucket basket",
		["art_sky"] = "moon_crescent moon_cloud drop_rain cloud_puff sun_cloud umbrella moon_phases star_dipper lantern snow_star",
		["art_modes"] = "sword_broad shield_round skull_half hourglass icicles bolt_light heart_ink trophy",
		["art_sites"] = "map compass chest pyramid tree_oak hive palm lantern coins key_old",
		["art_luck"] = "clover horseshoe coins dice star_five star_fall torch flower_daisy",
		["art_wires"] = "lever bulb plug gear_pair coil nut screw wrench bolt_light chip",
		["art_liquids"] = "bucket bubbles wave_lines drop_splash drop_one drop_trail puddle hive",
		["art_seeds"] = "acorn sprout map mug hive heart_ink bread compass",
		["art_caves"] = "crystal_one ore gem_cut icicles cairn pebbles geode lantern bat mush_pair pickaxe crystal_cluster",
		// kinds of items
		["k_melee"] = "sword_chipped axe shield_round sabre mace dagger sword_broad flail spear warhammer sword_stuck helmet boomerang banner_torn",
		["k_ranged"] = "bow arrows flintlock bullets crossbow arrow_stuck feather_quill quiver bomb cannon spyglass feather_pair star_five bolt_light",
		["k_magic"] = "wand book_spell star_spark orb staff rune_circle crystal_one candle_three star_fall potion_tall flame_wisp hat_witch moon_crescent scroll",
		["k_summon"] = "whip butterfly_side hive raven feather_peacock staff eye_stalk star_dipper spider orb dragonfly horn bat rune_stone",
		["k_armor"] = "helmet breastplate shield_kite boots scales gem_cut shield_tower feather_down shackle ore warhammer laurel banner_long scarab",
		["k_shield"] = "shield_kite shield_round shield_tower sword_chipped helmet arrow_stuck banner_long scales breastplate mace star_compass flail laurel sword_broad",
		["k_potion"] = "potion_round potion_tall mortar potion_flask cauldron leaf_fern mush_fly potion_broken bubbles flower_bell root drop_one potion_heart mush_inkcap boil",
		["k_food"] = "mug bread cheese apple carrot cauldron campfire wheat pea_pod mush_fly",
		["k_fish"] = "fish_trout hook bobber rod fish_puffer bucket shell_spiral wave_lines seaweed bone_fish starfish fish_angler basket shell_conch bubbles",
		["k_boots"] = "boots boot_wing horseshoe feather_quill spring tracks_bird cloud_puff tracks_paw wing_bird star_fall compass clover tracks_deer leaf_oak",
		["k_wings"] = "wing_bird feather_quill wing_bat butterfly wing_fairy cloud_puff feather_down wing_dragon moth feather_pair sun_cloud dragonfly raven star_fall",
		["k_acc"] = "ring amulet watch compass gem_cut horseshoe key_heart mirror coins gem_drop scarab clover bell star_five ribbon",
	};
}

/// <summary>Stroke along the edge of a page: stitches, a double line, a ruler or a twig.</summary>
internal class Edge : Block
{
	private readonly int kind, seed;
	private readonly bool flat;
	private readonly float len;
	public bool Flat => flat;
	public Edge(int kind, bool flat, float len, int seed) { this.kind = kind; this.flat = flat; this.len = len; this.seed = seed; H = 0; W = 1; }
	public override void Draw(float x, float y)
	{
		var c = Color.Lerp(Book.Ink, Book.Accent, .5f) * .62f;
		Vector2 At(float t, float d) => flat ? new(x + t * len, y + d) : new(x + d, y + t * len);
		int n = (int)(len / 13);
		switch (kind)
		{
			case 0: for (int i = 0; i < n; i++) Book.Line(new[] { At((i + .1f) / n, 0), At((i + .62f) / n, 1) }, c, 1.6f, seed + i, .4f); break;
			case 1: Book.Line(new[] { At(0, 0), At(.5f, 1.5f), At(1, 0) }, c, 1.7f, seed); Book.Line(new[] { At(.04f, 5), At(.5f, 6), At(.9f, 5) }, c, 1.1f, seed + 2); break;
			case 2: Book.Line(new[] { At(0, 0), At(1, 0) }, c, 1.4f, seed, .4f); for (int i = 0; i <= n; i++) Book.Line(new[] { At(i / (float)n, 0), At(i / (float)n, i % 5 == 0 ? 9 : 5) }, c, 1.1f, seed + i, .2f); break;
			default:
				Book.Line(Enumerable.Range(0, 25).Select(i => At(i / 24f, MathF.Sin(i * .55f + seed) * 3)).ToList(), c, 1.6f, seed, .4f);
				for (int i = 1; i < n / 2; i++) { float t = i * 2f / n, s = i % 2 == 0 ? 1 : -1; var a = At(t, 0); var b = At(t + 7 / len, s * 9); Book.Line(new[] { a, Vector2.Lerp(a, b, .5f) + new Vector2(flat ? -3 : 3 * s, flat ? 3 * s : -3), b, a }, c, 1.2f, seed + i, .3f); }
				break;
		}
	}
}
