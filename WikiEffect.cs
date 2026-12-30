using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Everything the game knows about effects: names, kinds, and which things give them.</summary>
internal static class Effects
{
	/// <summary>An effect as it is written in the data: Terraria/24 or the full name of the mod.</summary>
	public static string Key(int b) => b < BuffID.Count ? "Terraria/" + b : BuffLoader.GetBuff(b)?.FullName ?? "";
	private static string Class(int b) => b < BuffID.Count ? "" : BuffLoader.GetBuff(b)?.Name ?? "";
	public static LoreData.Fx Data(int b) => LoreData.All.fx.GetValueOrDefault(Key(b));

	/// <summary>Marks of whips have no name in the game, they are called after their whip.</summary>
	public static string Name(int b)
	{
		string n = b > 0 && b < BuffLoader.BuffCount ? Lang.GetBuffName(b) : "";
		if (!n.StartsWith("BuffName."))
			return n.Length > 1 ? char.ToUpper(n[0]) + n[1..] : n;
		int whip = b == BuffID.TentacleSpike ? ItemID.TentacleSpike : LoreData.Id(Data(b)?.arms?.FirstOrDefault());
		return whip > 0 ? FargoGuide.T("LoreMark", Lang.GetItemNameValue(whip)) : n[9..];
	}

	/// <summary>What the game itself writes under the icon.</summary>
	public static string Said(int b)
	{
		string t = Lang.GetBuffDescription(b)?.Replace("\n", " ").Trim() ?? "";
		return t.StartsWith("BuffDescription.") || t.StartsWith("Mods.") || t.EndsWith(':') || b == BuffID.ManaSickness ? "" : Info.Clean(t);
	}

	/// <summary>What stands nearby and gives the effect, or the thing that has to be worn for it: the game does not link them.</summary>
	private static readonly Dictionary<int, int[]> near = new()
	{
		[BuffID.Campfire] = new[] { (int)ItemID.Campfire }, [BuffID.HeartLamp] = new[] { (int)ItemID.HeartLantern }, [BuffID.StarInBottle] = new[] { (int)ItemID.StarinaBottle }, [BuffID.Sunflower] = new[] { (int)ItemID.Sunflower }, [BuffID.CatBast] = new[] { (int)ItemID.CatBast },
		[BuffID.AmmoBox] = new[] { (int)ItemID.AmmoBox }, [BuffID.Bewitched] = new[] { (int)ItemID.BewitchingTable }, [BuffID.Clairvoyance] = new[] { (int)ItemID.CrystalBall }, [BuffID.Sharpened] = new[] { (int)ItemID.SharpeningStation }, [BuffID.WarTable] = new[] { (int)ItemID.WarTable },
		[BuffID.WaterCandle] = new[] { (int)ItemID.WaterCandle }, [BuffID.PeaceCandle] = new[] { (int)ItemID.PeaceCandle }, [BuffID.ShadowCandle] = new[] { (int)ItemID.ShadowCandle }, [BuffID.SugarRush] = new[] { (int)ItemID.SliceOfCake }, [BuffID.Honey] = new[] { (int)ItemID.HoneyBucket },
		[BuffID.IceBarrier] = new[] { (int)ItemID.FrozenTurtleShell, ItemID.FrozenShield }, [BuffID.Panic] = new[] { (int)ItemID.PanicNecklace, ItemID.SweetheartNecklace }, [BuffID.PaladinsShield] = new[] { (int)ItemID.PaladinsShield, ItemID.HeroShield }, [BuffID.BrainOfConfusionBuff] = new[] { (int)ItemID.BrainOfConfusion },
		[BuffID.Werewolf] = new[] { (int)ItemID.MoonCharm, ItemID.MoonShell, ItemID.CelestialShell }, [BuffID.Merfolk] = new[] { (int)ItemID.NeptunesShell, ItemID.MoonShell, ItemID.CelestialShell }, [BuffID.ShadowDodge] = new[] { (int)ItemID.HallowedMask, ItemID.HallowedPlateMail, ItemID.HallowedGreaves },
		[BuffID.LeafCrystal] = new[] { (int)ItemID.ChlorophyteMask, ItemID.ChlorophytePlateMail, ItemID.ChlorophyteGreaves }, [BuffID.RapidHealing] = new[] { (int)ItemID.PalladiumMask, ItemID.PalladiumBreastplate, ItemID.PalladiumLeggings }, [BuffID.TitaniumStorm] = new[] { (int)ItemID.TitaniumMask, ItemID.TitaniumBreastplate, ItemID.TitaniumLeggings },
		[BuffID.BeetleEndurance1] = new[] { (int)ItemID.BeetleHelmet, ItemID.BeetleShell, ItemID.BeetleLeggings }, [BuffID.BeetleMight1] = new[] { (int)ItemID.BeetleHelmet, ItemID.BeetleScaleMail, ItemID.BeetleLeggings }, [BuffID.SolarShield1] = new[] { (int)ItemID.SolarFlareHelmet, ItemID.SolarFlareBreastplate, ItemID.SolarFlareLeggings },
		[BuffID.StardustGuardianMinion] = new[] { (int)ItemID.StardustHelmet, ItemID.StardustBreastplate, ItemID.StardustLeggings }, [BuffID.NebulaUpLife1] = new[] { (int)ItemID.NebulaHelmet, ItemID.NebulaBreastplate, ItemID.NebulaLeggings },
		[BuffID.SwordWhipPlayerBuff] = new[] { (int)ItemID.SwordWhip }, [BuffID.ScytheWhipPlayerBuff] = new[] { (int)ItemID.ScytheWhip }, [BuffID.CoolWhipPlayerBuff] = new[] { (int)ItemID.CoolWhip }, [BuffID.ThornWhipPlayerBuff] = new[] { (int)ItemID.ThornWhip },
		[BuffID.ParryDamageBuff] = new[] { (int)ItemID.DD2SquireDemonSword, ItemID.BouncingShield }, [BuffID.BallistaPanic] = new[] { (int)ItemID.SquireGreatHelm, ItemID.SquirePlating, ItemID.SquireGreaves }, [BuffID.HeartyMeal] = new[] { (int)ItemID.HamBat }, [BuffID.SoulDrain] = new[] { (int)ItemID.SoulDrain },
		[BuffID.ChaosState] = new[] { (int)ItemID.RodofDiscord }, [BuffID.ManaSickness] = new[] { (int)ItemID.LesserManaPotion, ItemID.ManaPotion, ItemID.GreaterManaPotion, ItemID.SuperManaPotion }, [BuffID.PotionSickness] = new[] { (int)ItemID.LesserHealingPotion, ItemID.HealingPotion, ItemID.GreaterHealingPotion, ItemID.SuperHealingPotion },
		[BuffID.TentacleSpike] = new[] { (int)ItemID.TentacleSpike }, [BuffID.BloodButcherer] = new[] { (int)ItemID.BloodButcherer }, [BuffID.BoneJavelin] = new[] { (int)ItemID.BoneJavelin }, [BuffID.StardustMinionBleed] = new[] { (int)ItemID.StardustCellStaff }, [BuffID.Oiled] = new[] { (int)ItemID.AleThrowingGlove },
		[BuffID.Stinky] = new[] { (int)ItemID.StinkPotion }, [BuffID.Lovestruck] = new[] { (int)ItemID.LovePotion }, [BuffID.Burning] = new[] { (int)ItemID.Meteorite, ItemID.Hellstone }, [BuffID.NoBuilding] = new[] { (int)ItemID.DD2ElderCrystalStand },
	};

	private static Dictionary<int, List<(int type, int time)>> given;
	private static HashSet<int> mounts, minions;
	private static void Build()
	{
		lock (kinds)
			if (given == null)
				Gather();
	}
	private static void Gather()
	{
		var g = new Dictionary<int, List<(int, int)>>();
		mounts = new();
		minions = new();
		foreach (var i in ContentSamples.ItemsByType.Values)
			if (i.buffType > 0 && !ItemID.Sets.Deprecated[i.type])
			{
				(g.TryGetValue(i.buffType, out var l) ? l : g[i.buffType] = new()).Add((i.type, i.buffTime));
				if (i.mountType >= 0)
					mounts.Add(i.buffType);
				else if (i.damage > 0 && i.CountsAsClass(DamageClass.Summon))
					minions.Add(i.buffType);
			}
		var rides = ContentSamples.ItemsByType.Values.Where(i => i.mountType >= 0).ToLookup(i => i.mountType, i => i.type);
		for (int n = 0; n < Mount.mounts.Length; n++)
			if (Mount.mounts[n] is { buff: > 0 } m)
			{
				mounts.Add(m.buff);
				var l = g.TryGetValue(m.buff, out var q) ? q : g[m.buff] = new();
				l.AddRange(rides[n].Where(t => l.All(z => z.Item1 != t)).Select(t => (t, 0)).ToList());
			}
		foreach (string s in new[] { "Omnistation", "Semistation" })
			if (ModContent.TryFind("Fargowiltas/" + s, out ModBuff b) && ModContent.TryFind("Fargowiltas/" + s, out ModItem it))
				g[b.Type] = new() { (it.Type, 0) };
		foreach (var (b, l) in near)
			if (!g.ContainsKey(b))
				g[b] = l.Select(t => (t, 0)).ToList();
		// a bath in it lasts longer than a bottle
		g[BuffID.Honey] = new() { (ItemID.HoneyBucket, 1800), (ItemID.BottledHoney, 900) };
		// the second and the third step come from the same armor
		foreach (var (to, from) in new[] { (BuffID.BeetleEndurance2, BuffID.BeetleEndurance1), (BuffID.BeetleEndurance3, BuffID.BeetleEndurance1), (BuffID.BeetleMight2, BuffID.BeetleMight1), (BuffID.BeetleMight3, BuffID.BeetleMight1), (BuffID.SolarShield2, BuffID.SolarShield1), (BuffID.SolarShield3, BuffID.SolarShield1) })
			g[to] = g[from];
		foreach (int b in new[] { BuffID.NebulaUpLife1, BuffID.NebulaUpLife2, BuffID.NebulaUpLife3, BuffID.NebulaUpMana1, BuffID.NebulaUpMana2, BuffID.NebulaUpMana3, BuffID.NebulaUpDmg1, BuffID.NebulaUpDmg2, BuffID.NebulaUpDmg3 })
			g[b] = near[BuffID.NebulaUpLife1].Select(t => (t, 0)).ToList();
		// what the mod does in its code: read there and written down
		foreach (var (k, fx) in LoreData.All.fx)
			if (fx.src != null && LoreData.Id("b:" + k) - global::FargoGuide.Lore.Buffs is > 0 and var b && !g.ContainsKey(b))
				g[b] = fx.src.Select(LoreData.Id).Where(t => t > 0).Select(t => (t, 0)).ToList();
		given = g;
	}
	public static List<(int type, int time)> Given(int b) { Build(); return given.GetValueOrDefault(b) ?? new(); }

	private static readonly HashSet<int> camp = new() { BuffID.Clairvoyance, BuffID.Campfire, BuffID.HeartLamp, BuffID.AmmoBox, BuffID.Sunflower, BuffID.MonsterBanner, BuffID.Bewitched, BuffID.PeaceCandle, BuffID.StarInBottle, BuffID.Sharpened, BuffID.DryadsWard, BuffID.SugarRush, BuffID.CatBast, BuffID.WarTable, BuffID.WaterCandle, BuffID.ShadowCandle },
		onFoe = new() { BuffID.Midas, BuffID.BoneJavelin, BuffID.StardustMinionBleed, BuffID.DryadsWardDebuff, BuffID.Daybreak, BuffID.BetsysCurse, BuffID.Oiled, BuffID.TentacleSpike, BuffID.BloodButcherer, BuffID.ShadowFlame },
		good = new() { BuffID.Tipsy, BuffID.Werewolf, BuffID.Merfolk, BuffID.BrainOfConfusionBuff, BuffID.HeartyMeal };
	private static readonly HashSet<string> onFoeMod = new() { "MagicalCurseBuff", "PungentGazeBuff", "HellFireMarkedBuff", "HiveDamageBuff", "SoulBurnBuff", "SublimationBuff", "ApprenticeEarthBuff", "ApprenticeWillBuff", "ChlorophyteSpored", "EarthPoison", "LeadPoisonBuff", "LeadPoisonSpreadBuff", "MoltenAmplifyBuff", "NaturePoison", "OriPoisonBuff", "ShadowAmplifyBuff", "SolarFlareBuff", "DestroyerWhipDebuff", "TailWhipDebuff", "SkewerBleed", "WoodDrop" },
		goodMod = new() { "BerserkerInstallBuff", "TwinsInstallBuff", "SuperchargedBuff", "PoweroftheCosmosBuff", "SolarResonance", "VortexResonance", "NebulaResonance", "StardustResonance", "DeerSinewBuff", "SadismBuff" };

	private static readonly Dictionary<int, string> kinds = new();
	/// <summary>Harm, Fargo (harm of the mod), Foe, Drink, Flask, Food, Camp, Gear, Souls, Cool, Call, Minion, Mount, Pet, Light.</summary>
	public static string Kind(int b)
	{
		// the kinds are first asked for by a task while the game loads
		lock (kinds)
			return kinds.TryGetValue(b, out var k) ? k : kinds[b] = Sort(b);
	}
	private static string Sort(int b)
	{
		Build();
		string c = Class(b), mod = b < BuffID.Count ? "" : BuffLoader.GetBuff(b)?.Mod.Name;
		var from = Given(b);
		return Main.lightPet[b] ? "Light" : Main.vanityPet[b] ? "Pet" : mounts.Contains(b) || BuffID.Sets.BasicMountData[b] != null ? "Mount" : minions.Contains(b) || c.Contains("Minion") ? "Minion"
			: onFoe.Contains(b) || onFoeMod.Contains(c) || BuffID.Sets.IsATagBuff[b] && b < BuffID.Count ? "Foe" : BuffID.Sets.IsAFlaskBuff[b] ? "Flask" : BuffID.Sets.IsWellFed[b] ? "Food" : camp.Contains(b) || c is "Omnistation" or "Semistation" ? "Camp"
			: c.Contains("CD") || c.Contains("Cooldown") || c == "MutantRebirthBuff" ? "Cool"
			: mod == "Fargowiltas" ? "Call"
			: Main.debuff[b] && !good.Contains(b) && !goodMod.Contains(c) || b is BuffID.OnFire3 or BuffID.Frostburn2 ? mod == "" ? "Harm" : "Fargo"
			: from.Any(q => q.time > 0 && ContentSamples.ItemsByType[q.type].consumable) ? "Drink" : mod == "" ? "Gear" : "Souls";
	}
	public static bool Bad(int b) => Kind(b) is "Harm" or "Fargo" or "Foe" or "Cool";

	public static IEnumerable<int> Shown()
	{
		for (int b = 1; b < BuffLoader.BuffCount; b++)
			if (Name(b).Length > 0)
				yield return b;
	}

	private static readonly string[] order = { "Harm", "Fargo", "Foe", "Drink", "Flask", "Food", "Camp", "Gear", "Souls", "Cool", "Call", "Minion", "Mount", "Pet", "Light" };
	public static IEnumerable<(string kind, List<int> l)> Groups()
	{
		// the same picture with the same name is shown once: three steps of one armor
		var all = Shown().GroupBy(Kind).ToDictionary(g => g.Key, g => g.DistinctBy(Name).ToList());
		foreach (string k in order)
			if (all.TryGetValue(k, out var l) && l.Count > 0)
				yield return (k, l);
	}

	/// <summary>Colours and drawings of a page: fire is red, cold is blue, poison is green.</summary>
	public static string Mood(int b)
	{
		string c = Class(b);
		if (b is BuffID.OnFire or BuffID.OnFire3 or BuffID.Burning or BuffID.CursedInferno or BuffID.Horrified or BuffID.TheTongue or BuffID.Oiled or BuffID.Daybreak || c is "ShadowflameBuff" or "DaybrokenBuff" or "FlamesoftheUniverseBuff" or "OiledBuff" or "FusedBuff" or "SoulBurnBuff" or "MoltenAmplifyBuff")
			return "wof";
		if (b is BuffID.Frostburn or BuffID.Frostburn2 or BuffID.Chilled or BuffID.Frozen or BuffID.Warmth)
			return "deer";
		if (b is BuffID.Poisoned or BuffID.Venom or BuffID.Webbed || c is "IvyVenomBuff" or "SwarmingBuff" or "BeeDamageBuff" or "ChlorophyteSpored" or "NaturePoison")
			return "plant";
		if (b is BuffID.WindPushed or BuffID.Suffocation || c is "QuicksandBuff" or "CoffinTossBuff" or "GrabbedBuff")
			return "coffin";
		if (b is BuffID.MoonLeech or BuffID.Obstructed or BuffID.VortexDebuff or BuffID.Electrified || c is "CurseoftheMoonBuff" or "LightningRodBuff" or "UnstableBuff" or "PoweroftheCosmosBuff" || c.EndsWith("Resonance"))
			return "ml";
		if (c.StartsWith("Mutant"))
			return "mutant";
		if (c.StartsWith("Abom"))
			return "abom";
		if (c is "OceanicMaulBuff" or "OceanicSealBuff" or "BaronsBurdenBuff" || b is BuffID.Wet or BuffID.Gills or BuffID.Merfolk or BuffID.Flipper)
			return "baron";
		if (c is "SmiteBuff" or "HallowIlluminatedBuff" or "SqueakyToyBuff" or "HexedBuff")
			return "hm";
		return Kind(b) switch { "Harm" or "Cool" => "skel", "Fargo" => "ev_blood", "Foe" => "eye", "Pet" or "Light" or "Mount" or "Minion" => "start", _ => "g_buffs" };
	}

	/// <summary>Effects that do nearly the same: from one page to the next.</summary>
	private static readonly string[][] families =
	{
		new[] { "24", "323", "39", "44", "324", "153", "67", "204", "FargowiltasSouls/ShadowflameBuff", "FargowiltasSouls/DaybrokenBuff", "FargowiltasSouls/FlamesoftheUniverseBuff", "FargowiltasSouls/OiledBuff" },
		new[] { "20", "70", "FargowiltasSouls/IvyVenomBuff", "FargowiltasSouls/RottingBuff", "FargowiltasSouls/SwarmingBuff" },
		new[] { "30", "FargowiltasSouls/AnticoagulationBuff", "FargowiltasSouls/BleedingOutBuff", "FargowiltasSouls/OceanicMaulBuff", "FargowiltasSouls/BloodthirstyBuff" },
		new[] { "32", "46", "160", "197", "137", "194", "FargowiltasSouls/ClippedWingsBuff", "FargowiltasSouls/LowGroundBuff" },
		new[] { "47", "149", "156", "38", "FargowiltasSouls/StunnedBuff", "FargowiltasSouls/GrabbedBuff", "FargowiltasSouls/TimeFrozenBuff", "FargowiltasSouls/CoffinTossBuff" },
		new[] { "23", "35", "33", "196", "FargowiltasSouls/BoneFractureBuff", "FargowiltasSouls/SqueakyToyBuff", "FargowiltasSouls/HexedBuff" },
		new[] { "22", "80", "163", "31", "164", "FargowiltasSouls/UnstableBuff", "FargowiltasSouls/BerserkedBuff" },
		new[] { "36", "69", "195", "FargowiltasSouls/DefenselessBuff", "FargowiltasSouls/CurseoftheMoonBuff", "FargowiltasSouls/MarkedforDeathBuff", "FargowiltasSouls/SmiteBuff" },
		new[] { "21", "94", "88" }, new[] { "26", "206", "207", "25", "336", "332", "333", "334" }, new[] { "87", "89", "158", "146", "215", "48", "Fargowiltas/Semistation", "Fargowiltas/Omnistation" }, new[] { "93", "150", "29", "159", "348", "192" },
		new[] { "13", "106", "86", "157", "350", "146" }, new[] { "5", "2", "3", "114", "113", "115", "117" }, new[] { "9", "11", "12", "17", "111", "343" }, new[] { "121", "122", "123", "257" }, new[] { "4", "109", "15", "1", "103" }, new[] { "7", "6", "16", "110", "112" }, new[] { "307", "315", "326", "340", "309", "319", "310", "316", "313" },
		new[] { "144", "FargowiltasSouls/LightningRodBuff", "103", "FargowiltasSouls/SuperchargedBuff" }, new[] { "189", "203", "183", "169", "186", "337", "344" },
	};
	public static List<int> Kin(int b)
	{
		string me = Key(b).Replace("Terraria/", "");
		return families.Where(f => f.Contains(me)).SelectMany(f => f).Distinct().Where(k => k != me).Select(k => LoreData.Id("b:" + k)).Where(p => p != 0).Select(p => p - Lore.Buffs).ToList();
	}

	/// <summary>A second item for the same accessory while it is switched off: it is not shown twice.</summary>
	public static bool Twin(int type) => ItemLoader.GetItem(type)?.Name.EndsWith("Inactive") == true;

	/// <summary>Seconds or minutes, as people say it.</summary>
	public static string Span(float from, float to)
	{
		static string One(float s) => s < 90 ? FargoGuide.T("LoreSec", Round(s)) : FargoGuide.T("LoreMin", Round(s / 60));
		static string Round(float f) => (f < 10 && Math.Abs(f - MathF.Round(f)) > .15f ? f.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : MathF.Round(f).ToString("0")).Replace('.', FargoGuide.Russian ? ',' : '.');
		if (to < .05f)
			return "";
		if (to - from < .6f)
			return One(to);
		bool min = from >= 90;
		return min == to >= 90 ? (min ? Round(from / 60) : Round(from)) + "–" + One(to) : One(from) + " – " + One(to);
	}
}

/// <summary>The icon of an effect as large as a hand, in a double ring, and whether it helps or harms.</summary>
internal class EffectArt : Block
{
	private readonly int buff;
	private readonly bool bad;
	private readonly List<string> kind;
	private const float Box = 100;
	public EffectArt(int buff, float w)
	{
		this.buff = buff;
		W = w;
		bad = Effects.Bad(buff);
		kind = Fit(FargoGuide.T("LoreIs" + Effects.Kind(buff)), w - 14, .86f);
		H = Box + 44 + kind.Count * 20 + 6;
	}
	public override void Draw(float x, float y)
	{
		float cx = x + W / 2, cy = y + 18 + Box / 2;
		Book.Blot(cx - 92, y - 8, 184, Box + 52, buff, .46f);
		Book.Ring(cx - 74, cy - 70, 148, 140, Book.Accent * .8f, 2, buff, 1.06f);
		Book.Ring(cx - 68, cy - 64, 136, 128, Book.Ink * .35f, 1.2f, buff + 3, .95f);
		Book.Pixels(Measure.Ready(TextureAssets.Buff[buff]), null, cx, cy, Box, Box, 99, null, true);
		Book.Frame(cx - Box / 2 - 5, cy - Box / 2 - 5, Box + 10, Box + 10, Book.Ink * .7f, 1.8f, buff);
		var c = bad ? Book.Red : Book.Green;
		float ty = y + Box + 46, tw = kind.Max(k => Book.Width(k, .86f)), t0 = Book.Th;
		Book.Th = t0 - .03f;
		for (int i = 0; i < kind.Count; i++)
			Book.Text(kind[i], cx - Book.Width(kind[i], .86f) / 2, ty + i * 20, .86f, c);
		Book.Frame(cx - tw / 2 - 8, ty - 3, tw + 16, kind.Count * 20 + 5, c, 1.5f, buff);
		Book.Th = t0;
	}
}

internal static partial class Pages
{
	/// <summary>Page of a buff or a debuff.</summary>
	public static List<Page> Effect(int b)
	{
		Start(Effects.Mood(b));
		rng = new Random(b * 7919 + 11);
		facts = new();
		mobs = new();
		left = new();
		theme0 = theme0.OrderBy(_ => rng.Next()).ToList();
		Subject(Matter(b), false);
		kinds = false;
		dense = true;
		supply = 0;
		var data = Effects.Data(b);
		var given = Effects.Given(b);
		string kind = Effects.Kind(b);
		about = given.Take(3).Select(q => q.type).ToHashSet();
		New(0);
		var h = new Heading(Effects.Name(b), .66f, b);
		Put(h, R(0, 14), 2);
		sheet.Mark(0, 0, Page.Width, h.H + 6);
		bool right = rng.Next(2) == 0;
		var art = new EffectArt(b, 196);
		float ax = right ? Page.Width - art.W - 4 : 4;
		Put(art, ax, h.H + 12);
		sheet.Mark(ax - 4, h.H + 6, art.W + 8, art.H + 10);
		floor = h.H + 8;
		last = Vector2.Zero;

		// what it does: the words of the game and the numbers behind them
		string said = Effects.Said(b), mine = LoreData.Say(data?.t);
		if (mine.Length > 0)
			Head("LoreDoes", w => new TextBlock(mine, .94f, Book.Ink, w), 206, 222, 262, 424);
		if (said.Length > 0)
			Head(mine.Length > 0 ? "LoreSaid" : "LoreDoes", w => new TextBlock(said[^1] is '.' or '!' or '?' ? said : said + ".", .92f, mine.Length > 0 ? Book.Teal : Book.Ink, w), 206, 222, 262, 424);
		if (LoreData.Say(data?.foe) is { Length: > 0 } foe)
			Head("LoreFoe", w => new TextBlock(foe, .92f, Book.Ink, w), 206, 230, 262, 424);

		var by = (data?.by ?? Array.Empty<System.Text.Json.JsonElement[]>()).Select(q => (npc: -LoreData.Id("n:" + q[0].GetString()), level: q[1].GetInt32(), from: q[2].GetSingle(), to: q[3].GetSingle())).Where(q => q.npc > 0 && Wild.Has(q.npc)).ToList();
		var rows = new List<(string, string)>();
		var times = given.Where(q => q.time > 0).Select(q => q.time / 60f).Concat(by.SelectMany(q => new[] { q.from, q.to })).Where(t => t > 0).ToList();
		if (times.Count > 0)
			rows.Add((FargoGuide.T("LoreLasts"), Effects.Span(times.Min(), times.Max())));
		else if (Main.buffNoTimeDisplay[b] && kind is "Camp" or "Pet" or "Light" or "Mount" or "Minion")
			rows.Add((FargoGuide.T("LoreLasts"), FargoGuide.T(kind == "Camp" ? "LoreWhileNear" : "LoreWhileOn")));
		if (Main.debuff[b] && kind is "Harm" or "Fargo")
		{
			rows.Add((FargoGuide.T("LoreNurse"), FargoGuide.T(BuffID.Sets.NurseCannotRemoveDebuff[b] ? "LoreNo" : "LoreYes")));
			if (BuffID.Sets.LongerExpertDebuff[b])
				rows.Add((FargoGuide.T("LoreHarder"), FargoGuide.T("LoreLonger")));
		}
		if (Main.persistentBuff[b])
			rows.Add((FargoGuide.T("LoreDeath"), FargoGuide.T("LoreStays")));
		if (rows.Count > 0)
		{
			int seed = note++;
			Head("LoreNumbers", w => new WorldLedger(rows, seed, w), 200, 222, 262);
		}

		// where it comes from
		string Lasts(int time) => time > 0 ? Effects.Span(time / 60f, time / 60f) : null;
		if (given.Count > 0)
		{
			string key = kind is "Harm" or "Foe" ? "LoreFrom" : kind == "Camp" ? "LoreNear" : "LoreGives";
			if (given.Count < 6)
			{
				int seed = note;
				note += 6;
				Head(key, w => new Grid(given.Select((q, i) => (Func<float, Block>)(z => new WorldEntry(q.type, Lasts(q.time), seed + i, z, 46))), w), given.Count > 2 ? new[] { 424f, 212 } : new[] { 206f, 230 });
			}
			else
				Heap(given.OrderByDescending(q => q.time).Select(q => (new[] { q.type }, Lasts(q.time))).ToList(), 46, key);
		}
		// who puts it on you: those who always do it first, one of each name
		var who = by.OrderBy(q => q.level).DistinctBy(q => Progress.ChapterOf(q.npc) ?? Lang.GetNPCNameValue(q.npc)).ToList();
		if (who.Count > 0)
		{
			// when all of them do it only there, the title says so
			bool ev = who.All(q => q.level == 2);
			string Word((int npc, int level, float from, float to) q)
			{
				string t = Effects.Span(q.from, q.to), only = ev ? null : q.level == 2 ? FargoGuide.T("LoreOnlyE") : q.level == 1 ? FargoGuide.T("LoreOnlyX") : null;
				return string.Join(", ", new[] { t, only }.Where(s => !string.IsNullOrEmpty(s)));
			}
			int seed = note;
			note += 12;
			var first = who.Take(who.Count > 12 ? 10 : 12).ToList();
			Head(ev ? "LoreByE" : "LoreBy", w => new Grid(first.Select((q, i) => (Func<float, Block>)(z => new WorldEntry(-q.npc, Word(q), seed + i, z, 44, .88f))), w), first.Count > 3 ? new[] { 424f } : new[] { 206f, 222 });
			var rest = who.Skip(first.Count).Take(18).ToList();
			if (rest.Count > 0)
				Head("LoreByMore", true, w => new WorldLanes(new[] { ("", rest.Select(q => (-q.npc, Word(q))).ToList()) }, seed, w, 38, 0), new[] { 300f, 360, 424 });
		}
		// what keeps it away
		var guard = (data?.guard ?? Array.Empty<string>()).Where(g => !g.StartsWith("set:")).Select(g => (type: LoreData.Id(g.StartsWith("buff:") ? g[5..] : g), drink: g.StartsWith("buff:"))).Where(g => g.type > 0 && !Effects.Twin(g.type)).ToList();
		var sets = (data?.guard ?? Array.Empty<string>()).Where(g => g.StartsWith("set:")).Select(g => g[4..].Split(',').Select(LoreData.Id).ToList()).Where(l => l.All(t => t > 0)).ToList();
		if (guard.Count + sets.Count > 0)
		{
			var first = guard.OrderBy(g => ContentSamples.ItemsByType[g.type].rare).Take(guard.Count > 9 ? 7 : 9).ToList();
			int seed = note;
			note += 8;
			if (first.Count > 0)
				Head("LoreGuard", w => new Grid(first.Select((g, i) => (Func<float, Block>)(z => new WorldEntry(g.type, g.drink ? FargoGuide.T("LoreDrink") : null, seed + i, z, 44))), w), first.Count > 2 ? new[] { 424f, 212 } : new[] { 206f, 230 });
			var more = guard.Where(g => !first.Contains(g)).Select(g => (new[] { g.type }, (string)null)).ToList();
			// the addition is never read before the list itself
			dense = false;
			if (more.Count > 0)
				Heap(more, 44, "LoreGuardMore");
			dense = true;
			if (sets.Count > 0)
				Heap(sets.SelectMany(l => l).Distinct().Take(12).Select(t => (new[] { t }, (string)null)).ToList(), 44, "LoreGuardSet");
		}
		// what the player can do with it
		var arms = (data?.arms ?? Array.Empty<string>()).Select(LoreData.Id).Where(t => t > 0).ToList();
		if (arms.Count is > 0 and < 5 && given.All(g => !arms.Contains(g.type)))
		{
			int seed = note;
			note += 5;
			Head("LoreArms", w => new Grid(arms.Select((t, i) => (Func<float, Block>)(z => new WorldEntry(t, null, seed + i, z, 46))), w), arms.Count > 2 ? new[] { 424f, 212 } : new[] { 206f, 230 });
		}
		else if (arms.Count > 4)
			Heap(arms.OrderBy(t => ContentSamples.ItemsByType[t].rare).Take(24).Select(t => (new[] { t }, (string)null)).ToList(), 46, kind == "Flask" ? "LoreGives" : "LoreArms");
		if (arms.Count > 0 || kind is "Foe" or "Flask")
			Immune(b);
		var kin = Effects.Kin(b).Where(k => Effects.Name(k).Length > 0).Take(8).ToList();
		// pets and mounts have nobody close to them: the facing page shows others of their kind
		if (kin.Count < 5 && pages.Count % 2 == 1)
			kin = kin.Concat(Beside(b)).Distinct().Take(8).ToList();
		if (kin.Count > 0)
		{
			int seed = note;
			note += 8;
			Func<float, Block> full = w => new Grid(kin.Select((k, i) => (Func<float, Block>)(z => new BuffWay(k, null, seed + i, z))), w);
			float[] wide = kin.Count > 3 ? new[] { 424f } : new[] { 206f, 222 };
			// these alone are not worth another two pages: icons without names need less room
			if (pages.Count % 2 == 1)
				Facing("LoreKin", full, wide);
			else if (!Tuck(Named("LoreKin", full, seed), wide))
				Tuck(Named("LoreKin", w => new WorldIcons(kin.Select(global::FargoGuide.Lore.Buff).ToList(), seed, w), seed), new[] { 212f, 312, 424 });
		}
		Round(given.Select(g => g.type).Concat(guard.Select(g => g.type)).Prepend(int.MinValue).ToList(), Onward(b));
		return End();
	}

	private static Func<float, Block> Named(string key, Func<float, Block> make, int seed) => w => new Titled(new Heading(FargoGuide.T(key), .43f, seed, Math.Clamp(w + 46, 236, 420)), make(w), seed);
	private static List<NPC> plain;
	/// <summary>Bosses and ordinary enemies this effect does not work on.</summary>
	private static void Immune(int b)
	{
		var open = GuideData.Chapters.Where(c => c.ev == 0 && Progress.Unlocked(c.Index)).Select(c => c.b.FirstOrDefault(q => !q.Mini)).Where(q => q is { Type: > 0 }).Select(q => q.Type).ToList();
		bool Safe(int npc) => ContentSamples.NpcsByNetId.TryGetValue(npc, out var s) && s.buffImmune[b];
		List<(int, string)> Row(IEnumerable<int> l) => l.Select(n => (-n, (string)null)).ToList();
		var rows = new List<(string, List<(int, string)>)>();
		var no = open.Where(Safe).ToList();
		if (no.Count > 0 && no.Count < open.Count)
			rows.Add((FargoGuide.T("LoreWorks"), Row(open.Except(no))));
		if (no.Count > 0)
			rows.Add((FargoGuide.T("LoreFails"), Row(no)));
		// ordinary enemies are looked up once, in an order that mixes the places
		plain ??= ContentSamples.NpcsByNetId.Values.Where(n => n.type > 0 && n.netID > 0 && !n.boss && !n.townNPC && !n.friendly && n.damage > 0 && n.lifeMax > 40 && Wild.Places(n.type).Count > 0 && Progress.ChapterOf(n.type) == null).OrderBy(n => (n.type * 2654435761) % 1000).ToList();
		var mobs = plain.Where(n => n.buffImmune[b]).DistinctBy(n => Lang.GetNPCNameValue(n.type)).Take(12).Select(n => n.type).ToList();
		if (mobs.Count > 0)
			rows.Add((FargoGuide.T("LoreFailsMob"), Row(mobs)));
		if (rows.Count == 0)
			return;
		int seed = note++;
		Head("LoreImmune", w => new WorldLanes(rows, seed, w, 36), 360, 424);
	}
}
