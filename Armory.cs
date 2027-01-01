using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Knows how early everything can be had. Things of Terraria and Fargo have a table, things of all other mods are placed by themselves:
/// by their recipes, by who drops them and by the place their bosses have in Boss Checklist.
/// </summary>
internal static class Armory
{
	private class File { public Dictionary<string, int> x; public Dictionary<string, Dictionary<string, string>> s; }

	private static Dictionary<string, int> steps = new();
	private static readonly Dictionary<int, int> table = new(), level = new();
	/// <summary>Nobody drops, sells or makes these, only their rarity tells something.</summary>
	private static readonly HashSet<int> guessed = new();
	private static readonly Dictionary<int, List<int>> stations = new();
	private static string built;

	public static void Load(Mod mod)
	{
		table.Clear();
		built = null;
		have.Clear();
		if (!mod.FileExists("Assets/stage.json"))
			return;
		var f = JsonSerializer.Deserialize<File>(mod.GetFileBytes("Assets/stage.json"), new JsonSerializerOptions { IncludeFields = true });
		steps = f.x;
		foreach (var (from, l) in f.s)
			foreach (var (s, ids) in l)
				foreach (string id in ids.Split(' '))
					if (GuideData.Item(from + "/" + id) is > 0 and var type)
						table[type] = int.Parse(s);
	}

	/// <summary>Step of a boss chapter on the way. Bosses of one tier share a step.</summary>
	public static int Step(string k) => steps.GetValueOrDefault(k, 0);

	/// <summary>Things of the game and of Fargo were chosen by hand, everything else is judged by numbers.</summary>
	public static bool Ours(int type) => type < ItemID.Count || ItemLoader.GetItem(type)?.Mod.Name.StartsWith("Fargowiltas") == true;

	/// <summary>A creature is met after this step: a boss by its chapter or by its place in Boss Checklist, everybody else by what it drops or by its strength.</summary>
	private static readonly Dictionary<int, int> met = new();
	public static int Met(int npc)
	{
		if (met.TryGetValue(npc, out int s))
			return s;
		if (Progress.ChapterOf(npc) is { } k && steps.TryGetValue(k, out s))
			return met[npc] = s;
		if (ChecklistLink.Place(npc) is { } at)
			return met[npc] = at;
		var n = ContentSamples.NpcsByNetId[npc];
		if (npc < NPCID.Count)
		{
			// what only a few creatures drop tells when they live
			var own = Progress.Loot(npc).Where(d => table.ContainsKey(d.Type) && Sources.Drops(d.Type).Count < 4).Select(d => table[d.Type]).ToList();
			if (own.Count > 0)
				return met[npc] = own.Min();
		}
		int life = n.lifeMax, hit = n.damage;
		if (n.boss)
		{
			var like = GuideData.Chapters.Take(GuideData.Bosses).Where(c => c.b.Any(b => !b.Mini && b.Type > 0 && ContentSamples.NpcsByNetId[b.Type].lifeMax <= life * 1.05f)).Select(c => Step(c.k)).DefaultIfEmpty(0).Max();
			return met[npc] = like;
		}
		return met[npc] = hit >= 120 && life >= 6000 ? Step("ml") : hit >= 85 && life >= 500 || life >= 2500 ? Step("plant") : hit >= 46 || life >= 300 ? Step("hm") : 0;
	}

	private static int ByRarity(int type) => ContentSamples.ItemsByType[type].rare switch { <= 1 => 0, 2 => 5, 3 => 8, 4 => 11, 5 => 14, 6 => 14, 7 => 16, 8 => 17, 9 => 19, 10 => 20, _ => 21 };

	private static void Build()
	{
		string key = Main.worldID + "|" + Main.GameMode + "|" + Progress.Eternity + "|" + ChecklistLink.Entries.Count;
		if (built == key)
			return;
		built = key;
		level.Clear();
		guessed.Clear();
		met.Clear();
		have.Clear();
		foreach (var (t, s) in table)
			level[t] = s;
		if (stations.Count == 0)
			foreach (var i in ContentSamples.ItemsByType.Values)
				if (i.type > 0 && i.createTile >= 0)
					(stations.TryGetValue(i.createTile, out var l) ? l : stations[i.createTile] = new()).Add(i.type);
		var open = new List<int>();
		foreach (int t in ContentSamples.ItemsByType.Keys)
		{
			if (t <= 0 || level.ContainsKey(t))
				continue;
			// nobody knows when a plain creature of another mod begins to live; a boss with a place in the checklist knows it, so he is asked first
			var who = Sources.Drops(t).Select(q => q.npc).Distinct().ToList();
			if (t >= ItemID.Count && who.Where(n => n < NPCID.Count || Progress.ChapterOf(n) != null || ChecklistLink.Place(n) != null).ToList() is { Count: > 0 } sure)
				who = sure;
			int s = who.Select(Met).Concat(Sources.Boxes(t).Where(q => level.ContainsKey(q.box)).Select(q => level[q.box])).DefaultIfEmpty(99).Min();
			if (s < 99)
				level[t] = s;
			else if (GuideData.Recipes(t).Count == 0)
			{
				// sold, found in a chest or caught: the numbers have to do
				// a thing of the makers with the strength of a god and the rarity of a stone: nobody is meant to have it
				var odd = ContentSamples.ItemsByType[t];
				level[t] = odd.rare is >= 0 and <= 4 && odd.damage > 60 + ByRarity(t) * 40 ? 99 : ByRarity(t);
				guessed.Add(t);
			}
			if (GuideData.Recipes(t).Count > 0)
				open.Add(t);
		}
		for (int round = 0; round < 14; round++)
		{
			bool moved = false;
			foreach (int t in open)
			{
				int was = level.GetValueOrDefault(t, 99);
				foreach (var r in GuideData.Recipes(t))
				{
					int s = 0;
					bool sure = true;
					foreach (var q in r.requiredItem)
					{
						int best = 99, who = 0;
						foreach (int v in GuideData.Variants(r, q.type))
							if (level.TryGetValue(v, out int z) && z < best)
								(best, who) = (z, v);
						s = Math.Max(s, best);
						sure &= !guessed.Contains(who);
					}
					foreach (int tile in r.requiredTile)
						if (stations.TryGetValue(tile, out var l))
							s = Math.Max(s, l.Min(i => level.GetValueOrDefault(i, i < ItemID.Count ? 0 : 99)));
					// "forged by somebody", "after this or that": only the mod knows when that is, the rarity has to do
					if (t >= ItemID.Count && !Ours(t) && r.Conditions.Count > 0)
						(s, sure) = (Math.Max(s, ByRarity(t)), false);
					if (s >= was)
						continue;
					level[t] = was = s;
					moved = true;
					if (sure)
						guessed.Remove(t);
					else
						guessed.Add(t);
				}
			}
			if (!moved)
				break;
		}
		// a weak creature may drop a thing for much later: things of this rarity do not exist earlier
		foreach (int t in ContentSamples.ItemsByType.Keys)
			if (t >= ItemID.Count && !table.ContainsKey(t) && level.TryGetValue(t, out int s) && s < 99)
			{
				int least = ContentSamples.ItemsByType[t].rare switch { <= 3 => 0, <= 6 => 11, 7 => 14, 8 => 16, 9 => 19, _ => 20 };
				if (ContentSamples.ItemsByType[t].rare is > 11 or < 0 || s >= least)
					continue;
				level[t] = least;
				guessed.Add(t);
			}
	}

	/// <summary>Things that stand as this crafting station.</summary>
	public static List<int> Placers(int tile)
	{
		Build();
		return stations.GetValueOrDefault(tile);
	}

	/// <summary>After which step the thing can be had, 99 if nobody knows a way.</summary>
	public static int Level(int type)
	{
		Build();
		return level.GetValueOrDefault(type, 99);
	}
	public static bool Guessed(int type)
	{
		Build();
		return guessed.Contains(type);
	}

	// ---------- what the bosses that are already beaten give ----------
	private static readonly Dictionary<string, HashSet<int>> have = new();

	/// <summary>Things that would normally come only later, but the bosses that give them are beaten in this world: their drops and all that can be made of them now.</summary>
	public static HashSet<int> Early(Chapter c)
	{
		Build();
		int x = Step(c.k);
		var done = GuideData.Chapters.Take(GuideData.Bosses).Where(d => d != c && d.k is not ("start" or "hm") && Step(d.k) >= x && Progress.Done(d)).ToList();
		var others = ChecklistLink.Entries.Where(e => e.Branch && e.Step >= x && e.Down).ToList();
		string key = c.k + "|" + string.Join(",", done.Select(d => d.k)) + "|" + string.Join(",", others.Select(e => e.Key));
		if (have.TryGetValue(key, out var set))
			return set;
		have[key] = set = new();
		if (done.Count == 0 && others.Count == 0)
			return set;
		foreach (int n in done.SelectMany(d => d.b.Where(b => !b.Mini).Select(b => b.Type)).Concat(others.SelectMany(e => e.Npcs)))
			foreach (var d in Progress.Loot(n).Concat(Progress.Eternity ? Progress.Loot(n, true) : new()))
				if (Level(d.Type) >= x)
					set.Add(d.Type);
		bool Can(int t) => Level(t) < x || set.Contains(t);
		for (int round = 0; round < 6; round++)
		{
			int was = set.Count;
			foreach (int t in set.ToList().SelectMany(GuideData.AnyUse).Distinct())
				if (!Can(t) && GuideData.Recipes(t).Any(r => r.requiredItem.All(q => GuideData.Variants(r, q.type).Any(Can)) && r.requiredTile.All(z => !stations.TryGetValue(z, out var l) || l.Any(Can))))
					set.Add(t);
			if (set.Count == was)
				break;
		}
		return set;
	}

	/// <summary>Can it be had before this boss as the world stands now. Only bosses of one tier need the question, all others come in order.</summary>
	public static bool Open(Chapter c, int type) => c.k is "start" or "hm" || Progress.Tier(c.k).Length == 0 || Level(type) < Step(c.k) || Early(c).Contains(type);

	// ---------- weapons ----------
	/// <summary>Class of a weapon, "any" for damage that belongs to no class of the game, null for things that are no weapons.</summary>
	public static string Class(int type)
	{
		if (Info.KindOf(type) is not { } kind || Purpose.Of(type) == null)
			return null;
		var i = ContentSamples.ItemsByType[type];
		if (Guilds.Of(type) is { } guild)
			return guild;
		return kind is "whip" or "minion" or "sentry" ? "summon" : i.CountsAsClass(DamageClass.Magic) ? "magic" : i.CountsAsClass(DamageClass.Ranged) || i.CountsAsClass(DamageClass.Throwing) ? "ranged" : i.CountsAsClass(DamageClass.Melee) ? "melee" : "any";
	}

	/// <summary>Damage in a second as the card of the weapon promises it. Only good for comparing weapons of one kind.</summary>
	public static float Power(int type)
	{
		var i = ContentSamples.ItemsByType[type];
		if (i.CountsAsClass(DamageClass.Summon) && !i.CountsAsClass(DamageClass.SummonMeleeSpeed))
			return i.damage * 3;
		int beat = i.channel ? 20 : i.shoot > 0 && i.useTime > 0 ? Math.Min(i.useTime, i.useAnimation) : i.useAnimation;
		return i.damage * 60f / Math.Max(5, beat + i.reuseDelay);
	}

	private static float Middle(List<float> l) => l.Count == 0 ? 0 : l.OrderBy(q => q).ElementAt(l.Count / 2);
	/// <summary>How strong the weapon is beside those that are advised for this boss, 1 is the same.</summary>
	public static float Ratio(Chapter c, string cls, int type)
	{
		if (c.wep == null || !c.wep.TryGetValue(cls, out var a))
			return 0;
		var l = a.one.Concat(a.many).Select(GuideData.Item).Where(t => t > 0).ToList();
		string kind = Info.KindOf(type);
		var same = l.Where(t => Info.KindOf(t) == kind).Select(Power).ToList();
		float par = Middle(same.Count > 1 ? same : l.Select(Power).ToList());
		return par <= 0 ? 0 : Power(type) / par;
	}

	private static List<int> weapons;
	private static string weaponsFor;
	/// <summary>All weapons of the game and of every mod that is switched on. What nobody can get is not among them.</summary>
	private static IEnumerable<int> Weapons()
	{
		Build();
		if (weaponsFor != built)
			(weaponsFor, weapons) = (built, ContentSamples.ItemsByType.Keys.Where(t => t > 0 && !ItemID.Sets.Deprecated[t] && Class(t) != null && Level(t) < 99).ToList());
		return weapons;
	}

	private static readonly string[] order = { "melee", "ranged", "magic", "summon", "any" };
	private static int Marks(int t) => Purpose.Of(t) is { } o ? o.boss * 2 + o.mob : 0;

	/// <summary>Everything new for this class since the boss before: weapons of the last step and what beaten bosses give already.</summary>
	public static List<int> Fresh(Chapter c, string cls)
	{
		int x = Step(c.k), from = c.k is "start" ? 0 : c.k == "hm" ? Step("wof") : steps.Values.Where(s => s < x).DefaultIfEmpty(0).Max(), till = c.k is "start" or "hm" ? x : x - 1;
		var early = Early(c);
		return Weapons().Where(t => (Level(t) >= from && Level(t) <= till || early.Contains(t)) && (cls == null || Class(t) == cls || Class(t) == "any" && !Ours(t) && !Guilds.Is(cls)))
			.OrderBy(t => Ours(t) ? 0 : 1).ThenByDescending(Marks).ThenByDescending(Power).ToList();
	}

	/// <summary>Weapons made of what beaten bosses of the same tier gave: the best of them, if they are as strong as the others here.</summary>
	public static List<int> Won(Chapter c, string cls)
	{
		var early = Early(c);
		return early.Where(t => Ours(t) && Class(t) == cls && Ratio(c, cls, t) >= .7f).OrderByDescending(Marks).ThenByDescending(t => Ratio(c, cls, t)).Take(6).ToList();
	}

	/// <summary>The weapons of other mods that fit here: they can be had by now and are neither much weaker nor suspiciously strong.</summary>
	public static List<int> Strangers(Chapter c, string cls, int most)
	{
		int x = Step(c.k);
		var early = Early(c);
		return Weapons().Where(t => !Ours(t) && (Class(t) == cls || Class(t) == "any" && cls == "melee") && (Level(t) < x || c.k is "start" or "hm" && Level(t) <= x || early.Contains(t)))
			.Select(t => (t, r: Ratio(c, cls, t))).Where(q => q.r >= .75f && q.r <= (Guessed(q.t) ? 1.3f : 2.2f))
			.OrderBy(q => Guessed(q.t)).ThenByDescending(q => Math.Min(q.r, 1.6f) + Marks(q.t) * .08f).Take(most).Select(q => q.t).ToList();
	}

	/// <summary>
	/// The best weapons of a class that a mod has brought. Nobody has chosen any by hand, so they are measured against those that are advised here for all other classes:
	/// strong, good marks, and rather new than old.
	/// </summary>
	public static List<int> Best(Chapter c, string guild, int most)
	{
		int x = Step(c.k);
		var early = Early(c);
		var par = Middle((c.wep ?? GuideData.Chapters.Where(q => q.wep != null).OrderBy(q => Math.Abs(Step(q.k) - x)).First().wep).Where(q => q.Key != "summon").SelectMany(q => q.Value.one.Concat(q.Value.many)).Select(GuideData.Item).Where(t => t > 0).Select(Power).ToList());
		return Weapons().Where(t => Class(t) == guild && (Level(t) < x || c.k is "start" or "hm" && Level(t) <= x || early.Contains(t)))
			.Select(t => (t, r: Power(t) / Math.Max(1, par))).Where(q => q.r <= (Guessed(q.t) ? 1.8f : 3f))
			.OrderByDescending(q => Math.Min(q.r, 1.5f) + Marks(q.t) * .07f + Level(q.t) / (float)Math.Max(1, x) * .6f).Take(most).Select(q => q.t).ToList();
	}

	/// <summary>Where to get a thing of another mod, in one line.</summary>
	public static string Way(int type)
	{
		if (GuideData.Recipes(type).Count > 0)
			return Info.Parts(type);
		if (Sources.Drops(type).FirstOrDefault() is { npc: > 0 } d)
			return FargoGuide.T("AutoDrop", Lang.GetNPCNameValue(d.npc));
		if (Sources.Shop(type) is > 0 and var who)
			return FargoGuide.T("AutoSell", Lang.GetNPCNameValue(who));
		if (Sources.Boxes(type).FirstOrDefault() is { box: > 0 } b)
			return FargoGuide.T("AutoBox", Lang.GetItemNameValue(b.box));
		return FargoGuide.T("AutoNoWay");
	}

	// ---------- marks for weapons nobody has judged by hand ----------
	private static readonly Regex homing = new(@"\bhom(e|es|ing)\b|\bseek|\bchas(e|es|ing)\b|самонавод|преследу|сами? наход", RegexOptions.IgnoreCase),
		blast = new(@"explo|blast|burst|взрыв|взрыва", RegexOptions.IgnoreCase),
		many = new(@"pierc|penetrat|through (enemies|walls)|chain|multiple enem|nearby enem|all enem|bounc|пробива|пронза|сквозь враг|нескольк\w+ враг|ближайш\w+ враг|отскак|рикошет", RegexOptions.IgnoreCase),
		throws = new(@"\b(shoot|fire|launch|throw|cast|unleash|releas|rain|summon)|стреля|выпуска|запуска|броса|мета(ет|ют)|призыва", RegexOptions.IgnoreCase),
		swings = new(@"\b(swing|slash|stab|thrust|spin)|взмах|руб(ит|ят)|кол(ет|ют)|вращ", RegexOptions.IgnoreCase);

	/// <summary>0 close, 1 a few blocks away, 2 far, and how many enemies one attack hits. Null when neither the shot nor the description tells it.</summary>
	public static (int reach, int hits, bool seeks)? Judge(int type, string kind)
	{
		var i = ContentSamples.ItemsByType[type];
		var p = i.shoot > 0 && ContentSamples.ProjectilesByType.TryGetValue(i.shoot, out var q) ? q : null;
		string say = string.Join(" ", Info.Tooltip(type));
		bool own = p?.ModProjectile != null && p.aiStyle <= 0, held = i.noUseGraphic && i.noMelee;
		bool seeks = homing.IsMatch(say) || p != null && ProjectileID.Sets.CultistIsResistantTo[p.type];
		// a shot with rules of its own in a hand that shows nothing: a flail, a gun or a sword, only words can tell
		// swung like a sword, but nothing stays in the hand: it is thrown
		bool thrown = held && p != null && i.useStyle == ItemUseStyleID.Swing && i.shootSpeed > 4 && !i.channel;
		bool blind = own && held && !thrown && kind is not ("minion" or "sentry" or "whip" or "yoyo" or "bow" or "gun" or "gel" or "rocket" or "dart");
		// a blade drawn by its own shot: it only hits what the player himself could reach
		if (blind && p.ownerHitCheck && !homing.IsMatch(say) && !throws.IsMatch(say))
			return (0, p.penetrate is < 0 or > 2 || many.IsMatch(say) ? 3 : p.penetrate == 2 ? 2 : 1, false);
		if (blind && !homing.IsMatch(say) && !throws.IsMatch(say) && !swings.IsMatch(say) || kind == "any" && !thrown && !throws.IsMatch(say) && !swings.IsMatch(say) && !seeks)
			return null;
		int reach = kind is "minion" or "sentry" or "bow" or "gun" or "rocket" or "dart" ? 2 : kind is "whip" or "gel" or "spear" or "flail" ? 1 : thrown ? 2 : kind == "blade" ? 0 : blind ? seeks || throws.IsMatch(say) ? 2 : 1 : p == null ? 0 : 2;
		int hits = many.IsMatch(say) || blast.IsMatch(say) || kind is "blade" or "spear" or "flail" or "whip" or "gel" or "rocket" || p != null && p.aiStyle == ProjAIStyleID.Explosive || p != null && !held && (p.penetrate < 0 || p.penetrate > 2) && kind is not ("minion" or "sentry") ? 3
			: kind is "minion" or "sentry" or "boomerang" or "yoyo" || p?.penetrate == 2 ? 2 : 1;
		return (reach, hits, seeks);
	}
}
