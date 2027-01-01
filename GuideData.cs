using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Terraria;
using Terraria.GameContent.Events;
using Terraria.GameContent.ItemDropRules;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

internal class Plate { public float w; public float h; public List<float[]> l; }

internal class Boss
{
	public string npc, ru, en, art, tip;
	public bool mini;
	public List<string> it;
	public int Type;
	public string Name => npc == "126" ? Terraria.Localization.Language.GetTextValue("Enemies.TheTwins") : Type != 0 ? Lang.GetNPCNameValue(Type) : npc;
	public bool Mini => art != null;
}

internal class Chapter
{
	public string k;
	public string[] ru, en;
	public List<Boss> b;
	public Dictionary<string, List<List<string>>> rec;
	public Plate art;
	/// <summary>Armor by class: key of the set and what it is good for.</summary>
	public Dictionary<string, List<string[]>> arm;
	public Dictionary<string, Arsenal> wep;
	/// <summary>Accessories by class ("all" for everyone) and by purpose: D damage, S defense, M speed.</summary>
	public Dictionary<string, Dictionary<string, List<List<string>>>> acc;
	/// <summary>The Soul or Force this chapter is about, its parts and every raw thing they need.</summary>
	public string item;
	public List<Part> tree;
	public List<Place> get;
	/// <summary>Course of the fight, step by step, and short facts for the free corners.</summary>
	public List<Bit> fight, facts;
	/// <summary>Where to fight this boss and what to build for it.</summary>
	public string[] arena;
	/// <summary>Pages of the handbook.</summary>
	public List<Lesson> page;
	/// <summary>1 for events: they have tabs of their own at the bottom of the book. 2 for the handbook, its tabs are on the left.</summary>
	public int ev;
	public string icon, after;
	public string[] start;
	public List<string> it;
	public List<Foe> foes;
	public List<int> npcs;
	public int Index;
	public string Name => (FargoGuide.Russian ? ru : en)[0];
	public string Sub => (FargoGuide.Russian ? ru : en)[1];
	public string Hint => (FargoGuide.Russian ? ru : en)[2];
}

/// <summary>Weapons for one strong enemy, for a crowd, and all the others that make sense.</summary>
internal class Arsenal
{
	public List<string> one, many, more;
	/// <summary>Simple weapons that are good enough for ordinary enemies at this stage.</summary>
	public List<string> mob;
}
internal class Part { public string i, link; public int n; public List<Part> kids; }
internal class Place { public string p; public List<Need> l; }
internal class Need { public string i; public int n; public string[] t; }
internal class ArmorSet { public List<string> p; public string[] n, t, w; }

internal class Foe { public string ru, en; public int npc; public string Text => FargoGuide.Russian ? ru : en; }

internal class Entry
{
	public string id, c;
	public int s, ev, cr, any;
	public string[] k, ru, en;
	public int Type;
	/// <summary>Things that need either evil boss belong to the chapter of the evil this world has.</summary>
	public int Stage => any == 1 && WorldGen.crimson ? s + 1 : s;
	/// <summary>Where to get it. In Expert and above bosses give bags, so the Classic line would only confuse, and the other way round.</summary>
	public string[] Lines
	{
		get
		{
			var l = (FargoGuide.Russian ? ru : en) ?? Array.Empty<string>();
			string classic = FargoGuide.Russian ? " (обычный режим)" : " (Classic Mode)", bag = FargoGuide.Russian ? "Откройте: Мешок" : "Open: Treasure Bag";
			var q = l.Where(t => Main.expertMode ? !t.EndsWith(classic) : !t.StartsWith(bag)).Select(t => t.EndsWith(classic) ? t[..^classic.Length] : t).ToArray();
			return q.Length > 0 ? q : l;
		}
	}
	/// <summary>Can it be found, bought or dropped, not only crafted.</summary>
	public bool HasSource => ru is { Length: > 0 };
	public bool Fits(string cls) => cls == null || k == null || k.Contains(cls);
}

internal static class GuideData
{
	private class File { public List<Chapter> chapters; public List<Entry> items; public Dictionary<string, string[]> vanilla; public Dictionary<string, Plate> half; public Dictionary<string, ArmorSet> sets; public List<int> craft; }

	/// <summary>Bosses first, events after them, the handbook last.</summary>
	public static List<Chapter> Chapters = new();
	public static int Bosses;
	/// <summary>Index of the first page of the handbook and of the first Soul after it.</summary>
	public static int Handbook, Souls;
	/// <summary>Lists of the menu: before Hardmode, Hardmode, after the Moon Lord, Souls, Forces. An event stands right after the boss that opens it.</summary>
	public static readonly List<int>[] Menu = { new(), new(), new(), new(), new() };
	public static Dictionary<string, ArmorSet> Sets = new();
	/// <summary>Vanilla things that are made by hand, not found.</summary>
	public static HashSet<int> Craft = new();
	public static List<Entry> Items = new();
	public static Dictionary<int, Entry> ByType = new();
	public static Dictionary<int, string[]> Vanilla = new();
	public static Dictionary<string, Plate> Half = new();
	private static Dictionary<int, List<Recipe>> recipes = new();
	private static Dictionary<int, List<int>> usedIn = new(), anyUse = new();

	public static int Item(string id)
	{
		if (id.StartsWith("Terraria/"))
			return int.Parse(id.AsSpan(9));
		return ModContent.TryFind(id, out ModItem m) ? m.Type : 0;
	}

	public static void Load(Mod mod)
	{
		var f = JsonSerializer.Deserialize<File>(mod.GetFileBytes("Assets/guide.json"), new JsonSerializerOptions { IncludeFields = true });
		Chapters = f.chapters;
		Half = f.half;
		Bosses = Chapters.Count(c => c.ev == 0);
		Handbook = Bosses + Chapters.Count(c => c.ev == 1);
		Souls = Handbook + Chapters.Count(c => c.ev == 2);
		foreach (var l in Menu)
			l.Clear();
		int At(string k) => Chapters.FindIndex(c => c.k == k);
		for (int i = 0; i < Bosses; i++)
		{
			var l = Menu[i < At("hm") ? 0 : i < At("champ") ? 1 : 2];
			l.Add(i);
			// events under one boss stand in the order of the road
			foreach (int e in Enumerable.Range(Bosses, Handbook - Bosses).OrderBy(q => Array.FindIndex(RoadMap.Steps, s => s.k == Chapters[q].k)))
			{
				string from = RoadMap.Of(Chapters[e].k)?.under is { } under ? under : Chapters[e].after is not { } a ? Chapters[e].k == "ev_slime" ? "start" : "trojan" : a == "mech" ? "prime" : a == "wof" ? "hm" : a.Split(',')[^1];
				if (from == Chapters[i].k)
					l.Add(e);
			}
		}
		for (int i = Souls; i < Chapters.Count; i++)
			Menu[Chapters[i].k.EndsWith("Force") ? 4 : 3].Add(i);
		Sets = f.sets;
		Craft = f.craft.ToHashSet();
		for (int i = 0; i < Chapters.Count; i++)
		{
			Chapters[i].Index = i;
			foreach (var b in Chapters[i].b)
				b.Type = int.TryParse(b.npc, out int t) ? t : ModContent.TryFind(b.npc, out ModNPC n) ? n.Type : 0;
		}
		ByType.Clear();
		foreach (var e in f.items)
			if ((e.Type = Item(e.id)) > 0)
				ByType[e.Type] = e;
		Items = f.items.Where(e => e.Type > 0).ToList();
		Vanilla = f.vanilla.ToDictionary(p => int.Parse(p.Key), p => p.Value);
		recipes = new();
		usedIn = new();
		anyUse = new();
		foreach (var r in Main.recipe)
		{
			if (r == null || r.Disabled || r.createItem.IsAir)
				continue;
			// "two treasure bags into a weapon" is not how anyone plans a craft
			if (r.requiredItem.Count == 1 && ItemID.Sets.BossBag[r.requiredItem[0].type])
				continue;
			(recipes.TryGetValue(r.createItem.type, out var l) ? l : recipes[r.createItem.type] = new()).Add(r);
			bool ours = ByType.ContainsKey(r.createItem.type);
			foreach (var q in r.requiredItem)
				foreach (int t in Variants(r, q.type))
				{
					var a = anyUse.TryGetValue(t, out var z) ? z : anyUse[t] = new();
					if (!a.Contains(r.createItem.type))
						a.Add(r.createItem.type);
					if (!ours)
						continue;
					var u = usedIn.TryGetValue(t, out var x) ? x : usedIn[t] = new();
					if (!u.Contains(r.createItem.type))
						u.Add(r.createItem.type);
				}
		}
	}

	public static List<Recipe> Recipes(int type) => recipes.TryGetValue(type, out var l) ? l : new();
	public static List<int> UsedIn(int type) => usedIn.TryGetValue(type, out var l) ? l : new();

	/// <summary>Everything any recipe makes of it.</summary>
	public static List<int> AnyUse(int type) => anyUse.TryGetValue(type, out var l) ? l : new();

	/// <summary>Everything that is made of it, what is worth making first. Walls and furniture only when there is nothing else.</summary>
	public static List<int> AllUses(int type)
	{
		if (!anyUse.TryGetValue(type, out var l))
			return new();
		static int Worth(int t)
		{
			var i = ContentSamples.ItemsByType[t];
			return ByType.ContainsKey(t) ? 0 : i.damage > 0 && i.ammo == 0 ? 1 : i.accessory || i.defense > 0 ? 2 : i.buffType > 0 || i.healLife > 0 ? 3 : i.createWall > 0 || i.vanity || i.createTile >= 0 && !i.material ? 9 : 4;
		}
		var good = l.Where(t => Worth(t) < 9).OrderBy(Worth).ThenByDescending(t => ContentSamples.ItemsByType[t].rare).ToList();
		return good.Count > 0 ? good : l.ToList();
	}

	/// <summary>All items that fit this ingredient slot (recipe groups).</summary>
	public static IEnumerable<int> Variants(Recipe r, int type)
	{
		foreach (int g in r.acceptedGroups)
			if (RecipeGroup.recipeGroups.TryGetValue(g, out var gr) && gr.ContainsItem(type))
				return gr.ValidItems;
		return new[] { type };
	}

	/// <summary>Name of a group of parts. The mod builds some of them like a machine, and two crates may have the same name.</summary>
	public static string Group(string g, IEnumerable<int> any) => any.All(t => ContentSamples.ItemsByType[t].createTile == TileID.Banners) ? FargoGuide.T("AnyFlag") : System.Text.RegularExpressions.Regex.Replace(g, @"^(.+) (или|or) \1$", "$1");

	/// <summary>"Comes in the Frost Moon" sounds as if the thing itself came: whoever drops it is named first.</summary>
	private static string Who(int type, string s) => s != null && (s.StartsWith("Приходит в ") || s.StartsWith("Comes in the ") || s.StartsWith("Comes during ")) && Sources.Drops(type) is { Count: > 0 } l
		? FargoGuide.T("AutoDrop", Lang.GetNPCNameValue(l[0].npc)) + ". " + s : s;

	public static string Source(int type)
	{
		if (ByType.TryGetValue(type, out var e) && e.Lines.Length > 0)
			return Who(type, e.Lines[0]);
		if (Vanilla.TryGetValue(type, out var v))
			return Who(type, Sources.Named(new[] { type }, v[FargoGuide.Russian ? 0 : 1]));
		// ores and drops that only a conversion recipe makes: the words of their own page are the right ones
		return Origin.Of(type) is { k: not "craft" } o && o.Text.Length > 0 ? o.Text : null;
	}
}

/// <summary>One line of a drop table.</summary>
internal class Drop
{
	public int Type, Min, Max;
	/// <summary>Chance in this world, and in Classic, Expert and Master Mode.</summary>
	public float Rate;
	public float[] By = new float[3];
	public bool Bag;
	/// <summary>Difficulties where it falls without Eternity Mode as well, only for things of Eternity Mode.</summary>
	public int[] Free = Array.Empty<int>();
	/// <summary>What has to be true for it, in words: Hardmode, a place, the first kill. Empty when nothing is needed.</summary>
	public string When = "";
}

internal static class Progress
{
	private static Type world, mode;
	private static readonly Dictionary<string, PropertyInfo> props = new();
	/// <summary>Set only by the automated test.</summary>
	internal static HashSet<string> Fake;

	private static object Souls(string name)
	{
		if (world == null)
		{
			if (!ModLoader.TryGetMod("FargowiltasSouls", out var m))
				return null;
			world = m.Code.GetType("FargowiltasSouls.Core.Systems.WorldSavingSystem");
			mode = m.Code.GetType("FargowiltasSouls.Core.ModeHandler");
		}
		if (!props.TryGetValue(name, out var p))
			props[name] = p = (name.EndsWith("Mode") ? mode : world)?.GetProperty(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		return p?.GetValue(null);
	}

	private static bool Flag(string n) => Souls(n) is true;
	private static bool Arr(int i) => Souls("DownedBoss") is bool[] a && i < a.Length && a[i];
	public static bool Eternity => Flag("EternityMode");

	public static bool Down(Boss b) => Down(b.npc);

	/// <summary>Beaten according to the world or to Boss Checklist, where a boss can also be marked by hand.</summary>
	public static bool Down(string npc) => Fake != null ? Fake.Contains(npc) : World(npc) || ChecklistLink.Down(npc);

	private static bool World(string npc)
	{
		return npc switch
		{
			"50" => NPC.downedSlimeKing,
			"4" => NPC.downedBoss1,
			"13" => Flag("DownedEater") || NPC.downedBoss2 && !WorldGen.crimson && !Flag("DownedBrain"),
			"266" => Flag("DownedBrain") || NPC.downedBoss2 && WorldGen.crimson && !Flag("DownedEater"),
			"222" => NPC.downedQueenBee,
			"668" => NPC.downedDeerclops,
			"35" => NPC.downedBoss3,
			"113" => Main.hardMode,
			"657" => NPC.downedQueenSlime,
			"134" => NPC.downedMechBoss1,
			"125" or "126" => NPC.downedMechBoss2,
			"127" => NPC.downedMechBoss3,
			"262" => NPC.downedPlantBoss,
			"245" => NPC.downedGolemBoss,
			"636" => NPC.downedEmpressOfLight,
			"370" => NPC.downedFishron,
			"551" => DD2Event.DownedInvasionT3,
			"439" => NPC.downedAncientCultist,
			"398" => NPC.downedMoonlord,
			"FargowiltasSouls/TimberChampion" => Arr(0),
			"FargowiltasSouls/TerraChampion" => Arr(1),
			"FargowiltasSouls/EarthChampion" => Arr(2),
			"FargowiltasSouls/NatureChampion" => Arr(3),
			"FargowiltasSouls/LifeChampion" => Arr(4),
			"FargowiltasSouls/ShadowChampion" => Arr(5),
			"FargowiltasSouls/SpiritChampion" => Arr(6),
			"FargowiltasSouls/WillChampion" => Arr(7),
			"FargowiltasSouls/CosmosChampion" => Arr(8),
			"FargowiltasSouls/TrojanSquirrel" => Arr(9),
			"FargowiltasSouls/Lifelight" => Arr(10),
			"FargowiltasSouls/CursedCoffin" => Arr(11),
			"FargowiltasSouls/BanishedBaron" => Arr(12),
			"FargowiltasSouls/DeviBoss" => Flag("DownedDevi"),
			"FargowiltasSouls/AbomBoss" => Flag("DownedAbom"),
			"FargowiltasSouls/MutantBoss" => Flag("DownedMutant"),
			"FargowiltasSouls/Tyrantlion" => Flag("DownedTyrantlion"),
			"FargowiltasSouls/Escarghost" => Flag("DownedEscarghost"),
			"FargowiltasSouls/DragonSnatcher" => Flag("DownedDragonSnatcher"),
			_ => false,
		};
	}

	/// <summary>Is this boss, or the boss this is a part of, defeated.</summary>
	public static bool Beaten(int npc)
	{
		int n = Whole(npc);
		return Down(n < NPCID.Count ? n.ToString() : NPCLoader.GetNPC(n)?.FullName ?? "");
	}

	private static readonly Dictionary<int, string> chapterOf = new();
	/// <summary>Key of the chapter if this creature is its main boss or a part of it.</summary>
	public static string ChapterOf(int npc)
	{
		if (chapterOf.TryGetValue(npc, out var k))
			return k;
		int n = Whole(npc);
		foreach (var c in GuideData.Chapters)
			if (c.ev == 0 && c.k != "champ" && c.b.Any(b => !b.Mini && (b.Type == n || Whole(b.Type) == n)))
				k = c.k;
		return chapterOf[npc] = k;
	}

	private static int Whole(int npc) => npc switch { 14 or 15 => 13, 267 => 266, 36 => 35, 114 or 115 => 113, >= 128 and <= 131 => 127, 135 or 136 => 134, 125 => 126, >= 246 and <= 249 => 245, 396 or 397 => 398, _ => npc };

	/// <summary>The game keeps no flag for these, but the bestiary counts kills.</summary>
	private static bool Killed(int npc) => Fake == null && Main.BestiaryTracker.Kills.GetKillCount(ContentSamples.NpcBestiaryCreditIdsByNpcNetIds[npc]) > 0;

	/// <summary>Is the chapter finished: every main boss of it is defeated.</summary>
	public static bool Done(Chapter c) => c.ev == 1 && ChecklistLink.Event(c.k) || c.k switch
	{
		"start" => true,
		_ when c.ev >= 2 => true,
		"ev_blood" => Killed(NPCID.BloodNautilus),
		"ev_slime" => NPC.downedSlimeKing,
		"ev_eclipse" => Killed(NPCID.Mothron),
		"ev_goblin" => NPC.downedGoblins,
		"ev_ooa" => DD2Event.DownedInvasionT1 || DD2Event.DownedInvasionT2 || DD2Event.DownedInvasionT3,
		"ev_legion" => NPC.downedFrost,
		"ev_pirate" => NPC.downedPirates,
		"ev_pumpkin" => NPC.downedHalloweenKing,
		"ev_frost" => NPC.downedChristmasIceQueen,
		"ev_martian" => NPC.downedMartians,
		"ev_lunar" => NPC.downedTowerSolar && NPC.downedTowerNebula && NPC.downedTowerVortex && NPC.downedTowerStardust,
		"hm" => Fake != null ? Fake.Contains("113") : Main.hardMode,
		"champ" => c.b.All(Down),
		_ => c.b.Where(b => !b.Mini).All(Down),
	};

	/// <summary>Bosses of one tier: they are fought in any order, and all of them come before what follows.</summary>
	private static readonly string[] mechs = { "twins", "destroyer", "prime" }, late = { "betsy", "empress", "duke" };
	public static string[] Tier(string k) => mechs.Contains(k) ? mechs : late.Contains(k) ? late : Array.Empty<string>();

	/// <summary>The evil of the other kind of world.</summary>
	private static bool Foreign(string k) => k is "eater" or "brain" && k == "brain" != WorldGen.crimson;

	/// <summary>
	/// The chapter that comes next: the first unfinished one after the last victory, but never past a boss that cannot be skipped.
	/// Whoever beats Skeletron Prime first is sent to the other two mechanical bosses and not to Plantera.
	/// </summary>
	public static int Next()
	{
		var l = GuideData.Chapters;
		bool Waits(int i) => !Foreign(l[i].k) && !Done(l[i]) && !(Skips.Allowed(l[i].k) && Skips.Is(l[i].k));
		var all = Enumerable.Range(0, GuideData.Bosses).ToList();
		int last = all.LastOrDefault(i => l[i].k != "hm" && Done(l[i])), gate = all.FirstOrDefault(i => RoadMap.Need(l[i].k) == "must" && Waits(i), GuideData.Bosses - 1);
		if (last >= gate)
			return gate;
		string k = l[last].k;
		// what to gather at the start and in early Hardmode is read before the next boss
		if (k == "start" && !GuidePlayer.Local.Seen("open:start"))
			return last;
		if (k == "wof" && !GuidePlayer.Local.Seen("open:hm"))
			return last + 1;
		int from = Tier(k) is { Length: > 0 } t ? l.FindIndex(c => c.k == t[0]) : last + 1;
		return Enumerable.Range(from, gate - from + 1).FirstOrDefault(Waits, gate);
	}

	/// <summary>Is it already time for this event: the eclipse may come after one mechanical boss, but it is worth something only after Plantera.</summary>
	public static bool Timely(int e)
	{
		string under = RoadMap.Of(GuideData.Chapters[e].k)?.under;
		int at = under == null ? -1 : GuideData.Chapters.FindIndex(c => c.k == under), next = Next();
		return at < next || at == next && RoadMap.Need(under) is "good" or "free" || Done(GuideData.Chapters[at]);
	}

	/// <summary>Index of the last chapter the player may read. Each victory opens the next one.</summary>
	public static int Top()
	{
		var l = GuideData.Chapters;
		int top = 1;
		for (int i = 0; i < GuideData.Bosses; i++)
			if (Done(l[i]) || (l[i].k == "champ" && l[i].b.Any(Down)))
				// what follows the mechanical bosses opens when all three are beaten
				top = Math.Max(top, mechs.Contains(l[i].k) && !l.Where(c => mechs.Contains(c.k)).All(Done) ? l.FindIndex(c => c.k == mechs[^1]) : i + 1);
		// bosses of one tier can be fought in any order, so their chapters open together; nobody has to wait for a boss that is only there if you like
		while (top < GuideData.Bosses - 1 && (l[top].k is "eater" or "hm" or "twins" or "destroyer" or "betsy" or "empress" or "duke" || RoadMap.Need(l[top].k) is "good" or "free"))
			top++;
		return Math.Min(top, GuideData.Bosses - 1);
	}

	public static bool Unlocked(int i) => GuideConfig.Instance.ShowAllChapters || Reached(i);

	/// <summary>The player has come so far, whatever the settings show.</summary>
	public static bool Reached(int i)
	{
		if (i < GuideData.Bosses)
			return i <= Top();
		if (i >= GuideData.Souls)
			return true;
		if (i >= GuideData.Handbook)
			return GuideData.Chapters[i].k != "g_abuse" || GuideConfig.Instance.ShowTricks;
		string a = GuideData.Chapters[i].after;
		// what can come at any time still waits for the boss it is worth coming after
		if (a == null && RoadMap.Of(GuideData.Chapters[i].k)?.under is { } under)
			return GuideData.Chapters.FindIndex(c => c.k == under) <= Top() || Done(GuideData.Chapters[i]);
		return a == null || (a == "mech" ? Down("134") || Down("126") || Down("127") : GuideData.Chapters.Where(c => a.Split(',').Contains(c.k)).Any(Done)) || Done(GuideData.Chapters[i]);
	}

	/// <summary>0 Classic, 1 Expert, 2 Master: the mode of this world.</summary>
	public static int Mode => Main.masterMode ? 2 : Main.expertMode ? 1 : 0;

	/// <summary>Does the rule work in this difficulty. The game only answers for its own one, so its conditions are told apart by name.</summary>
	/// <param name="other">true: the evil of the other kind counts too, it will be written beside the drop.</param>
	private static bool Fits(DropRateInfo d, int mode, bool other)
	{
		foreach (var c in d.conditions ?? new())
			switch (c.GetType().Name)
			{
				case "NeverTrue":
					return false;
				case "IsExpert" or "LegacyHack_IsBossAndExpert" when mode < 1:
				case "NotExpert" or "LegacyHack_IsBossAndNotExpert" or "IsCrimsonAndNotExpert" or "IsCorruptionAndNotExpert" when mode > 0:
				case "IsMasterMode" when mode < 2:
				case "NotMasterMode" or "EModeNotMasterDropCondition" when mode > 1:
					return false;
				case "IsCrimson" or "IsCrimsonAndNotExpert" when !other && !WorldGen.crimson:
				case "IsCorruption" or "IsCorruptionAndNotExpert" when !other && WorldGen.crimson:
					return false;
				case "IsExpert" or "LegacyHack_IsBossAndExpert" or "NotExpert" or "LegacyHack_IsBossAndNotExpert" or "IsMasterMode" or "NotMasterMode" or "IsCrimson" or "IsCorruption" or "IsCrimsonAndNotExpert" or "IsCorruptionAndNotExpert":
				case "EModeDropCondition" or "EModeNotMasterDropCondition":
					break;
				case "LockOutsideofCelebSeed" when Eternity && !Main.tenthAnniversaryWorld:
					return false;
				default:
					try
					{
						if (!c.CanShowItemDropInUI())
							return false;
					}
					catch { }
					break;
			}
		return true;
	}

	/// <summary>Only Eternity Mode has this rule.</summary>
	private static bool Eternal(DropRateInfo d) => d.conditions != null && d.conditions.Any(c => c.GetType().Name is "EModeDropCondition" or "EModeNotMasterDropCondition" or "FirstKillCondition" or "EModeEarlyBirdRewardDropCondition");

	/// <summary>Rules that give several things out of a list, also those that stand inside of other rules.</summary>
	private static IEnumerable<(int[] ids, int n)> Few(IItemDropRule r, int depth)
	{
		if (r == null || depth > 8)
			yield break;
		if (r is FewFromOptionsDropRule a && a.amount > 1)
			yield return (a.dropIds, a.amount);
		if (r is FewFromOptionsNotScaledWithLuckDropRule b && b.amount > 1)
			yield return (b.dropIds, b.amount);
		var inner = r is INestedItemDropRule ? r.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
			.SelectMany(f => f.GetValue(r) is IItemDropRule one ? new[] { one } : f.GetValue(r) is IItemDropRule[] some ? some : Array.Empty<IItemDropRule>()) : Array.Empty<IItemDropRule>();
		foreach (var q in (r.ChainedRules ?? new()).Select(c => c.RuleToChain).Concat(inner))
			foreach (var few in Few(q, depth + 1))
				yield return few;
	}

	private static List<DropRateInfo> Report(List<IItemDropRule> rules)
	{
		var l = new List<DropRateInfo>();
		foreach (var r in rules)
			try
			{
				int from = l.Count;
				r.ReportDroprates(l, new DropRateInfoChainFeed(1f));
				// "two of these four" is reported by the game as one of three
				foreach (var few in Few(r, 0))
					for (int i = from; i < l.Count; i++)
						if (few.ids.Contains(l[i].itemId))
							l[i] = l[i] with { dropRate = Math.Min(1, l[i].dropRate * few.n * (few.ids.Length - few.n + 1) / few.ids.Length) };
				// this rule has a condition but forgets to report it
				if (r is DropLocalPerClientAndResetsNPCMoneyTo0 { condition: { } hidden } own)
					for (int i = from; i < l.Count; i++)
						if (l[i].itemId == own.itemId)
						{
							var d = l[i];
							d.AddCondition(hidden);
							l[i] = d;
						}
			}
			catch { }
		return l.Where(d => d.itemId > 0 && !ItemID.Sets.CommonCoin[d.itemId] && (d.conditions == null || !d.conditions.Any(c => c.GetType().Name is "LockOutsideofCelebSeed" && !Main.tenthAnniversaryWorld || c.GetType().Name.StartsWith("Swarm")))).ToList();
	}

	/// <summary>
	/// Drop tables of a creature or of a box: what this world gives, what only Eternity Mode would add to it, and what needs another difficulty or the other evil.
	/// Every line knows its chance in all three difficulties.
	/// </summary>
	private static (List<Drop> here, List<Drop> eternal, List<Drop> other) Table(List<IItemDropRule> rules)
	{
		bool ety = Eternity;
		int now = Mode;
		// a boss of Expert Mode gives a bag, what lies in it belongs to the boss as well
		var all = Report(rules).Select(d => (d, bag: false, from: 0)).ToList();
		foreach (var bag in all.Where(q => ItemID.Sets.BossBag[q.d.itemId]).DistinctBy(q => q.d.itemId).ToList())
			all.AddRange(Report(Main.ItemDropsDB.GetRulesForItemID(bag.d.itemId)).Select(d => (d, true, Enumerable.Range(0, 3).Where(m => Fits(bag.d, m, false)).DefaultIfEmpty(9).Min())));
		List<Drop> here = new(), eternal = new(), other = new();
		foreach (var g in all.GroupBy(q => q.d.itemId))
		{
			bool plain = false;
			(DropRateInfo d, bool bag)? Best(int mode, bool only, bool evil)
			{
				(DropRateInfo d, bool bag)? best = null;
				foreach (var (d, bag, from) in g)
					if (mode >= from && (ety || Eternal(d) == only) && Fits(d, mode, evil) && (!plain || global::FargoGuide.When.Words(d.conditions, evil).Length == 0) && (best == null || best.Value.d.dropRate < d.dropRate))
						best = (d, bag);
				return best;
			}
			Drop Make((DropRateInfo d, bool bag) q, bool only, bool evil) => new()
			{
				Type = g.Key, Min = q.d.stackMin, Max = q.d.stackMax, Rate = q.d.dropRate, Bag = q.bag, When = global::FargoGuide.When.Words(q.d.conditions, evil),
				By = Enumerable.Range(0, 3).Select(m => Best(m, only, evil)?.d.dropRate ?? 0).ToArray(),
			};
			if (Best(now, false, false) is { } q)
			{
				var drop = Make(q, false, false);
				// the first victory gives it for sure, all the others with the usual chance: both are worth knowing
				if (drop.When.Length > 0 && (plain = true) && Best(now, false, false) is { } usual)
				{
					string once = drop.When + " " + Pages.Pct(drop.Rate) + (Odds.Amount(drop) is { Length: > 0 } n ? " " + n : "");
					drop = Make(usual, false, false);
					drop.When = once;
				}
				plain = false;
				here.Add(drop);
			}
			else if (!ety && Best(now, true, false) is { } e)
			{
				var d = Make(e, true, false);
				// relics fall in Master Mode anyway, Eternity Mode only adds the other difficulties
				d.Free = Enumerable.Range(0, 3).Where(m => Best(m, false, false) != null).ToArray();
				d.By = d.By.Select((r, m) => Math.Max(r, Best(m, false, false)?.d.dropRate ?? 0)).ToArray();
				eternal.Add(d);
			}
			else if (new[] { now, 1, 2, 0 }.Select(m => Best(m, false, true)).FirstOrDefault(b => b != null) is { } o)
				other.Add(Make(o, false, true));
		}
		return (here, eternal, other);
	}

	private static List<Drop> Sorted(List<Drop> l) => l.OrderByDescending(d => GuideData.ByType.ContainsKey(d.Type)).ThenByDescending(d => ItemID.Sets.BossBag[d.Type]).ThenByDescending(d => d.Rate).ToList();

	/// <summary>Enemies of Hardmode that come earlier in Eternity and carry other things until then.</summary>
	public static bool Early(int npc)
	{
		var l = new List<DropRateInfo>();
		try
		{
			foreach (var r in Main.ItemDropsDB.GetRulesForNPCID(npc, false))
				r.ReportDroprates(l, new DropRateInfoChainFeed(1f));
		}
		catch { }
		return l.Any(d => d.conditions != null && d.conditions.Any(c => c.GetType().Name == "EModeEarlyBirdLockDropCondition"));
	}

	/// <summary>What is inside a crate, a present or a bag.</summary>
	public static List<Drop> Inside(int item)
	{
		try { return Table(Main.ItemDropsDB.GetRulesForItemID(item)).here; }
		catch { return new(); }
	}

	/// <summary>All three lists of a creature at once, for the index of the whole game.</summary>
	public static (List<Drop> here, List<Drop> eternal, List<Drop> other) Loots(int npc)
	{
		if (npc != 0)
			try
			{
				var (a, b, c) = Table(Main.ItemDropsDB.GetRulesForNPCID(npc, false));
				return (Sorted(a), Sorted(b), Sorted(c));
			}
			catch (Exception e) { ModContent.GetInstance<FargoGuide>().Logger.Warn("Loot of " + npc + ": " + e.Message); }
		return (new(), new(), new());
	}

	/// <summary>What this boss drops in the current world: difficulty and Eternity Mode are taken into account.</summary>
	public static List<Drop> Loot(int npc, bool eternity = false) => eternity ? Loots(npc).eternal : Loots(npc).here;

	/// <summary>What any enemy may drop in the right place: keys, souls, presents.</summary>
	public static List<Drop> Anywhere()
	{
		try { return Table(Main.ItemDropsDB.GetRulesForNPCID(int.MinValue, true)).here; }
		catch { return new(); }
	}
}

/// <summary>Recipe Browser has no public call for "show this item", so its own fields are used. If they change, the click opens the card in the book instead.</summary>
internal static class RecipeLink
{
	private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	private static object Get(object o, string n, Type t = null)
	{
		for (t ??= o.GetType(); t != null; t = t.BaseType)
		{
			if (t.GetField(n, Any | BindingFlags.DeclaredOnly) is { } f)
				return f.GetValue(o);
			if (t.GetProperty(n, Any | BindingFlags.DeclaredOnly) is { } p)
				return p.GetValue(o);
		}
		return null;
	}
	private static void Call(object o, string n, params object[] a)
	{
		for (var t = o.GetType(); t != null; t = t.BaseType)
			if (t.GetMethods(Any | BindingFlags.DeclaredOnly).FirstOrDefault(m => m.Name == n && m.GetParameters().Length == a.Length) is { } q)
			{
				q.Invoke(o, a);
				return;
			}
		throw new MissingMethodException(o.GetType().Name, n);
	}
	private static object Inst(string type) => ModLoader.TryGetMod("RecipeBrowser", out var m) && m.Code.GetType("RecipeBrowser." + type) is { } t ? Get(null, "instance", t) : null;

	public static bool Show(int type)
	{
		try
		{
			object ui = Inst("RecipeBrowserUI"), cat = Inst("RecipeCatalogueUI");
			if (ui == null || cat == null)
				return false;
			Call(Get(ui, "tabController"), "SetPanel", 0);
			var show = ui.GetType().GetProperty("ShowRecipeBrowser", Any);
			if (show.GetValue(ui) is not true)
				show.SetValue(ui, true);
			Call(Get(cat, "itemDescriptionFilter"), "SetText", "");
			Call(Get(cat, "itemNameFilter"), "SetText", "");
			Call(Get(cat, "queryItem"), "ReplaceWithFake", type);
			return true;
		}
		catch (Exception e)
		{
			ModContent.GetInstance<FargoGuide>().Logger.Warn("Recipe Browser: " + e);
			return false;
		}
	}

	/// <summary>The item Recipe Browser is showing now, 0 if it is closed.</summary>
	public static int Showing()
	{
		try
		{
			object ui = Inst("RecipeBrowserUI");
			return ui != null && Get(ui, "ShowRecipeBrowser") is true && Get(Get(Inst("RecipeCatalogueUI"), "queryItem"), "item") is Item i ? i.type : 0;
		}
		catch { return 0; }
	}

	public static bool MouseOver()
	{
		try
		{
			object ui = Inst("RecipeBrowserUI");
			return ui != null && Get(ui, "ShowRecipeBrowser") is true && Get(ui, "mainPanel") is Terraria.UI.UIElement p && p.ContainsPoint(Main.MouseScreen);
		}
		catch { return false; }
	}
}

internal static class ChecklistLink
{
	private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
	private static bool failed;

	/// <summary>Offset of the Boss Checklist button from the bottom right corner of the screen.</summary>
	public static Microsoft.Xna.Framework.Vector2 Button()
	{
		if (!failed && ModLoader.TryGetMod("BossChecklist", out var m))
			try
			{
				object c = m.Code.GetType("BossChecklist.BossChecklist").GetField("BossLogConfig", Any).GetValue(null);
				return (Microsoft.Xna.Framework.Vector2)c.GetType().GetProperty("BossLogPos", Any).GetValue(c);
			}
			catch { failed = true; }
		return new(-270, -50);
	}

	private static object Log() => !failed && ModLoader.TryGetMod("BossChecklist", out var m) && m.Code.GetType("BossChecklist.Systems.BossLogSystem") is { } t
		? t.GetField("BossLog", Any)?.GetValue(t.GetField("Instance", Any)?.GetValue(null) ?? t.GetProperty("Instance", Any)?.GetValue(null)) : null;

	public static bool Open
	{
		get
		{
			try { return Log() is { } l && l.GetType().GetProperty("BossLogVisible", Any)?.GetValue(l) is true; }
			catch { failed = true; return false; }
		}
	}

	/// <summary>One boss, mini-boss or event as Boss Checklist lists it, from whatever mod it comes.</summary>
	public class Entry
	{
		public string Key, Mod, Name, Info;
		public bool Boss, Mini;
		public float At;
		public List<int> Npcs, Call;
		/// <summary>It belongs neither to the game nor to Fargo: a way of its own.</summary>
		public bool Branch;
		/// <summary>The step of the way after which it is meant to be fought.</summary>
		public int Step;
		/// <summary>The chapter that stands right before it in the checklist.</summary>
		public int After;
		public bool Down => Npcs.Any(n => n >= Terraria.ID.NPCID.Count && NPCLoader.GetNPC(n)?.FullName is { } id && Progress.Down(id));
	}
	private static List<Entry> entries;
	private static readonly Dictionary<int, int> place = new();

	/// <summary>Everything that Boss Checklist knows, in its order. Empty without it.</summary>
	public static List<Entry> Entries
	{
		get
		{
			if (entries != null)
				return entries;
			entries = new();
			place.Clear();
			if (failed || !ModLoader.TryGetMod("BossChecklist", out var m))
				return entries;
			try
			{
				object tracker = m.Code.GetType("BossChecklist.BossChecklist").GetField("bossTracker", Any).GetValue(null);
				foreach (object e in (System.Collections.IEnumerable)tracker.GetType().GetField("SortedEntries", Any).GetValue(tracker))
				{
					var t = e.GetType();
					object Of(string n) => t.GetField(n, Any)?.GetValue(e) ?? t.GetProperty(n, Any)?.GetValue(e);
					if (Of("hidden") is true)
						continue;
					string kind = Of("type").ToString(), from = (string)Of("modSource"), info = "";
					try { info = (string)Of("DisplaySpawnInfo"); } catch { }
					entries.Add(new Entry { Key = (string)Of("Key"), Mod = from, Name = ((string)Of("DisplayName") ?? "").Trim('.', ' ', '…'), Info = info ?? "", Boss = kind == "Boss", Mini = kind == "MiniBoss", At = (float)Of("progression"), Npcs = ((List<int>)Of("npcIDs"))?.ToList() ?? new(), Call = ((List<int>)Of("spawnItem"))?.ToList() ?? new() });
				}
			}
			catch (Exception e)
			{
				ModContent.GetInstance<FargoGuide>().Logger.Warn("Boss Checklist entries: " + e.Message);
			}
			// our chapters are the milestones: a boss of another mod stands after the last of them that comes before it
			var marks = GuideData.Chapters.Take(GuideData.Bosses).Select(c => (c: c.Index, s: Armory.Step(c.k), at: entries.Where(q => q.Boss && c.b.Any(b => !b.Mini && q.Npcs.Contains(b.Type))).Select(q => q.At).DefaultIfEmpty(-1).Min())).Where(q => q.at >= 0).ToList();
			foreach (var e in entries)
			{
				e.Branch = e.Mod != "Terraria" && !e.Mod.StartsWith("Fargowiltas") && (e.Boss || e.Mini) && e.Npcs.Count > 0;
				e.Step = marks.Where(q => q.at <= e.At).Select(q => q.s).DefaultIfEmpty(0).Max();
				e.After = marks.Where(q => q.at <= e.At).OrderBy(q => q.at).Select(q => q.c).LastOrDefault();
				if (e.Branch)
					foreach (int n in e.Npcs)
						place.TryAdd(n, e.Step);
			}
			return entries;
		}
	}
	/// <summary>Step of a boss from another mod, or null.</summary>
	public static int? Place(int npc) => Entries.Count > 0 && place.TryGetValue(npc, out int s) ? s : null;

	private static readonly HashSet<string> down = new();
	private static ulong frame;
	private static bool read;

	/// <summary>Reads the checklist: every boss or event that is ticked there counts as beaten here too.</summary>
	private static void Read()
	{
		if (failed || read && Main.GameUpdateCount - frame < 60)
			return;
		read = true;
		frame = Main.GameUpdateCount;
		down.Clear();
		if (!ModLoader.TryGetMod("BossChecklist", out var m))
			return;
		try
		{
			object tracker = m.Code.GetType("BossChecklist.BossChecklist").GetField("bossTracker", Any).GetValue(null);
			foreach (object e in (System.Collections.IEnumerable)tracker.GetType().GetField("SortedEntries", Any).GetValue(tracker))
			{
				var t = e.GetType();
				string key = (string)(t.GetField("Key", Any)?.GetValue(e) ?? t.GetProperty("Key", Any)?.GetValue(e));
				bool marked = t.GetProperty("MarkedAsDowned", Any)?.GetValue(e) is true;
				if (!marked && t.GetField("downed", Any).GetValue(e) is Func<bool> f && !f())
					continue;
				var ids = (List<int>)t.GetField("npcIDs", Any).GetValue(e);
				// both evil bosses share one flag of the game, so the checklist can not tell them apart by itself
				if (!marked && ids.Any(i => i is 13 or 14 or 15 or 266))
					continue;
				down.Add(key);
				if (t.GetField("type", Any).GetValue(e).ToString() == "Event")
					continue;
				foreach (int i in ids)
					down.Add(i < Terraria.ID.NPCID.Count ? i.ToString() : NPCLoader.GetNPC(i)?.FullName ?? "");
			}
		}
		catch (Exception e)
		{
			failed = true;
			ModContent.GetInstance<FargoGuide>().Logger.Warn("Boss Checklist: " + e.Message);
		}
	}

	public static bool Down(string npc)
	{
		Read();
		return down.Contains(npc);
	}

	public static bool Event(string k)
	{
		if (Progress.Fake != null)
			return false;
		Read();
		return k switch
		{
			"ev_blood" => down.Contains("Terraria BloodMoon"),
			"ev_goblin" => down.Contains("Terraria GoblinArmy"),
			"ev_ooa" => down.Contains("Terraria OldOnesArmy"),
			"ev_legion" => down.Contains("Terraria FrostLegion"),
			"ev_pirate" => down.Contains("Terraria PirateInvasion"),
			"ev_eclipse" => down.Contains("Terraria Eclipse"),
			"ev_pumpkin" => down.Contains("Terraria PumpkinMoon"),
			"ev_frost" => down.Contains("Terraria FrostMoon"),
			"ev_martian" => down.Contains("Terraria MartianMadness"),
			"ev_lunar" => down.Contains("Terraria LunarEvent"),
			_ => false,
		};
	}

	internal static IEnumerable<string> Dump() { Read(); return down; }
	public static void Forget() => (read, entries) = (false, null);

	public static void Close()
	{
		try { if (Open && Log() is { } l) l.GetType().GetMethod("ToggleBossLog", Any).Invoke(l, new object[] { false }); }
		catch { failed = true; }
	}
}
