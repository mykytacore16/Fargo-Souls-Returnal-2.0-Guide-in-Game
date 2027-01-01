using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Classes that other mods bring along: the ritualist, the rogue and whatever comes next. The book finds them by itself:
/// a kind of damage of its own with enough weapons, and for the sign the emblem that the Wall of Flesh drops for it, exactly as for the classes of the game.
/// </summary>
internal static class Guilds
{
	public class Guild
	{
		public string Key, Mod, Stem;
		public DamageClass Class;
		public int Sign, Weapons;
	}

	private const int Few = 6, Many = 14;
	private static List<Guild> all;
	private static readonly Dictionary<int, string> of = new();
	private static readonly DamageClass[] known = { DamageClass.Melee, DamageClass.Ranged, DamageClass.Magic, DamageClass.Summon };

	public static List<Guild> All
	{
		get
		{
			if (all == null)
				Find();
			return all;
		}
	}
	public static void Forget() => (all, kits, mine) = (null, null, null);
	public static Guild Get(string cls) => cls == null ? null : All.Find(g => g.Key == cls);
	public static bool Is(string cls) => Get(cls) != null;
	/// <summary>The class of this weapon if a mod has brought it, otherwise null.</summary>
	public static string Of(int type)
	{
		_ = All;
		return of.Count > 0 && ContentSamples.ItemsByType[type].DamageType is { } d ? of.GetValueOrDefault(d.Type) : null;
	}

	/// <summary>Name of any class. Known ones have a word of their own, others are called like their damage.</summary>
	public static string Title(string cls)
	{
		if (Get(cls) is not { } g)
			return FargoGuide.T("Class" + (cls ?? "all"));
		string own = "Mods.FargoGuide.UI.Guild_" + g.Class.Name;
		if (Language.Exists(own))
			return Language.GetTextValue(own);
		string s = Info.Clean(g.Class.DisplayName.Value).Trim();
		return s.Length > 1 ? char.ToUpper(s[0]) + s[1..] : g.Class.Name;
	}

	private static bool Weapon(Item i) => i.damage > 0 && !i.accessory && !(i.ammo > 0 && i.useStyle == 0) && i.pick <= 0 && i.axe <= 0 && i.hammer <= 0;

	private static void Find()
	{
		all = new();
		of.Clear();
		var l = Enumerable.Range(0, DamageClassLoader.DamageClassCount).Select(DamageClassLoader.GetDamageClass).Where(d => d?.Mod != null && d.Mod.Name != "ModLoader" && !d.Mod.Name.StartsWith("Fargowiltas")).ToList();
		// what only is a kind of melee or magic stays with the warrior and the mage
		var free = l.Where(d => !known.Any(d.CountsAsClass)).ToList();
		if (free.Count == 0)
			return;
		var count = ContentSamples.ItemsByType.Values.Where(i => i.type >= ItemID.Count && Weapon(i)).GroupBy(i => i.DamageType.Type).ToDictionary(g => g.Key, g => g.Count());
		var signs = Signs();
		foreach (var d in free.Where(d => !free.Any(o => o != d && d.CountsAsClass(o))))
		{
			var kin = l.Where(o => o == d || o.CountsAsClass(d)).ToList();
			int n = kin.Sum(o => count.GetValueOrDefault(o.Type)), sign = signs.FirstOrDefault(t => Raises(t, d));
			if (n < (sign > 0 ? Few : Many))
				continue;
			var g = new Guild { Key = d.FullName, Mod = d.Mod.Name, Class = d, Sign = sign, Weapons = n, Stem = Stem(d) };
			foreach (var o in kin)
				of.TryAdd(o.Type, g.Key);
			if (sign == 0)
				// no emblem: its first weapon stands for it
				g.Sign = ContentSamples.ItemsByType.Values.Where(i => i.type >= ItemID.Count && Weapon(i) && of.GetValueOrDefault(i.DamageType.Type) == g.Key).OrderBy(i => i.rare).ThenBy(i => i.value).First().type;
			all.Add(g);
		}
		all = all.OrderByDescending(g => g.Weapons).Take(6).ToList();
	}

	/// <summary>Emblems of other mods, those of the Wall of Flesh first.</summary>
	private static List<int> Signs() => ContentSamples.ItemsByType.Values.Where(i => i.type >= ItemID.Count && i.accessory && i.ModItem != null && i.ModItem.Name.Contains("Emblem", StringComparison.OrdinalIgnoreCase) && i.ModItem.Mod.Name.StartsWith("Fargowiltas") == false)
		.Select(i => i.type).OrderBy(t => Progress.Loot(NPCID.WallofFlesh).Any(d => d.Type == t) || Sources.Boxes(t).Any(b => b.box == ItemID.WallOfFleshBossBag) ? 0 : 1).ThenBy(t => ContentSamples.ItemsByType[t].rare).ToList();

	/// <summary>Is this the emblem of that class: put on, it makes its damage grow and not that of everybody.</summary>
	private static bool Raises(int type, DamageClass d)
	{
		try
		{
			var p = new Player();
			float own = p.GetTotalDamage(d).ApplyTo(1000), other = p.GetTotalDamage(DamageClass.Melee).ApplyTo(1000);
			ContentSamples.ItemsByType[type].Clone().ModItem.UpdateAccessory(p, true);
			return p.GetTotalDamage(d).ApplyTo(1000) > own + 5 && p.GetTotalDamage(DamageClass.Melee).ApplyTo(1000) < other + 5;
		}
		catch
		{
			return false;
		}
	}

	/// <summary>The part of the name of this damage that stays the same in every sentence.</summary>
	private static string Stem(DamageClass d)
	{
		string w = Info.Clean(d.DisplayName.Value).ToLower().Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(q => q.Length > 3 && q is not ("damage" or "урон" or "урона" or "шкоди")) ?? d.Name.ToLower();
		return w.Length > 7 && w[0] > 127 ? w[..^2] : w;
	}

	private static bool Tells(int type, string stem) => Info.Tooltip(type).Any(s => s.Contains(stem, StringComparison.OrdinalIgnoreCase));

	// ---------- what to wear ----------

	/// <summary>A whole suit of this class: what it gives together, and after which step it can be had.</summary>
	public record Kit(int[] Parts, string Bonus, int Level, int Defense);
	private static Dictionary<string, List<Kit>> kits;
	private static Dictionary<string, List<int>> mine;
	private static string told;

	private static void Wardrobe()
	{
		if (kits != null && told == Language.ActiveCulture.Name)
			return;
		told = Language.ActiveCulture.Name;
		(kits, mine) = (new(), new());
		var things = ContentSamples.ItemsByType.Values.Where(i => i.type >= ItemID.Count && i.ModItem != null && !i.vanity && !Armory.Ours(i.type)).ToList();
		foreach (var g in All)
		{
			g.Stem = Stem(g.Class);
			mine[g.Key] = things.Where(i => i.accessory && i.wingSlot < 0 && Tells(i.type, g.Stem)).Select(i => i.type).ToList();
			var l = kits[g.Key] = new();
			foreach (var h in things.Where(i => i.headSlot >= 0 && !i.accessory && Tells(i.type, g.Stem)))
			{
				var mates = things.Where(i => !i.accessory && i.ModItem.Mod == h.ModItem.Mod).ToList();
				Item body = null, legs = null;
				try
				{
					foreach (var b in mates.Where(i => i.bodySlot >= 0))
						foreach (var q in mates.Where(i => i.legSlot >= 0))
							if (body == null && h.ModItem.IsArmorSet(h, b, q))
								(body, legs) = (b, q);
				}
				catch { }
				if (body == null)
					continue;
				string bonus = "";
				try
				{
					var p = new Player();
					h.Clone().ModItem.UpdateArmorSet(p);
					bonus = Told(p.setBonus);
				}
				catch { }
				l.Add(new(new[] { h.type, body.type, legs.type }, bonus, new[] { h, body, legs }.Max(i => Armory.Level(i.type)), h.defense + body.defense + legs.defense));
			}
		}
	}

	/// <summary>The set bonus as sentences. A key that is not chosen yet has no name.</summary>
	private static string Told(string s)
	{
		var l = Info.Clean(s ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(q => Regex.Replace(Regex.Replace(q, @"\[(None|Нет|Не назначено)\]", FargoGuide.T("GuildKey")), @"\[([^\]\[]+)\]", "«$1»"));
		return string.Join(" ", l.Select(q => q[^1] is '.' or '!' or '?' or ':' or ',' ? q : q + "."));
	}

	/// <summary>The newest suits that can be had before this step.</summary>
	public static List<Kit> Kits(string cls, int step, int most)
	{
		Wardrobe();
		return kits.TryGetValue(cls, out var l) ? l.Where(k => k.Level < step).OrderByDescending(k => k.Level).ThenByDescending(k => k.Defense).Take(most).ToList() : new();
	}

	/// <summary>Accessories of other mods that speak of this class.</summary>
	public static List<int> Charms(string cls, int step, int most)
	{
		Wardrobe();
		return mine.TryGetValue(cls, out var l) ? l.Where(t => Armory.Level(t) < step).OrderByDescending(Armory.Level).ThenByDescending(t => ContentSamples.ItemsByType[t].rare).Take(most).ToList() : new();
	}
}

/// <summary>A suit of a class of another mod: its three parts, the defense, what the whole set gives and where it comes from.</summary>
internal class KitCard : Block
{
	private const float Box = 44, NS = .90f, TS = .82f, FS = .75f;
	private readonly Guilds.Kit k;
	private readonly int seed;
	private readonly List<string> name, tell, way;
	private readonly string guard;
	public KitCard(Guilds.Kit k, int seed, float w)
	{
		(this.k, this.seed, W) = (k, seed, w);
		name = Fit(Lang.GetItemNameValue(k.Parts[0]), w, NS);
		guard = FargoGuide.T("GuildDefense", k.Defense);
		// a very long set bonus would fill the page: then the first part speaks for itself
		string say = k.Bonus.Length is > 2 and < 190 ? k.Bonus : Info.Effect(k.Parts[0]);
		tell = Fit(say, w, TS);
		way = Fit(Armory.Way(k.Parts[0]), w, FS);
		way.AddRange(Fit(FargoGuide.T("GearMod", Info.Clean(ItemLoader.GetItem(k.Parts[0]).Mod.DisplayName)), w, FS));
		H = Box + 8 + name.Count * NS * 22 + 18 + tell.Count * TS * 22.5f + way.Count * FS * 22.5f + 6;
	}
	public override IEnumerable<int> Things => k.Parts;
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < 3; i++)
			Book.Thing(k.Parts[i], x + i * (Box + 10), y, Box, Box, max: 1.7f);
		y += Box + 8;
		Text(name, x, y - 1, NS, NS * 22, Book.Accent);
		y += name.Count * NS * 22;
		Book.Under(x, y - 1, name.Max(q => Book.Width(q, NS)), Book.Accent * .8f, 1.3f, seed);
		Book.Text(guard, x, y + 1, .78f, Book.Teal);
		y += 18;
		Text(tell, x, y, TS, TS * 22.5f, Book.Ink);
		y += tell.Count * TS * 22.5f;
		Text(way, x, y, FS, FS * 22.5f, Book.Faded);
	}
}

internal static partial class Pages
{
	private static void GuildWear(Chapter c, string guild)
	{
		int step = c.k is "start" or "hm" ? Armory.Step(c.k) + 1 : Armory.Step(c.k);
		Batch(Guilds.Kits(guild, step, 3).Select(k => { int seed = note++; return (Func<float, Block>)(w => new KitCard(k, seed, w)); }), "ArmorChoice", false, new[] { 208f, 230, 262, 300 });
	}

	/// <summary>Weapons of a class that a mod has brought: the best for now with the way to get them, all new ones and what is still good.</summary>
	private static void GuildArms(Chapter c, string guild, string head = "GuildBest", int most = 5)
	{
		var best = Armory.Best(c, guild, most);
		if (best.Count == 0)
		{
			Head(head, w => new TextBlock(FargoGuide.T("GuildNone", Guilds.Title(guild)), .92f, Book.Ink, w), 230, 270, 330);
			return;
		}
		int seed = note;
		note += best.Count;
		Head(head, w => new Pile(new Block[] { new TextBlock(FargoGuide.T("OtherModsText"), .84f, Book.Faded, w), new Stranger(best[0], seed, w) }, 6), 230, 270, 310);
		for (int i = 1; i < best.Count; i++)
		{
			int n = i;
			Place(w => new Stranger(best[n], seed + n, w), 208, 230, 260, 300);
		}
		if (head != "GuildBest")
			return;
		var fresh = Armory.Fresh(c, guild).Where(t => !best.Contains(t)).ToList();
		if (fresh.Count > 0)
			Rows(fresh, "AllNew", "AllNewText");
		var old = Armory.Best(c, guild, most + fresh.Count + 12).Where(t => !best.Contains(t) && !fresh.Contains(t)).Take(10).ToList();
		if (old.Count > 0)
			Rows(old, "StillGood", "GuildOld");
	}

	private static void GuildCharms(Chapter c, string guild)
	{
		int step = c.k is "start" or "hm" ? Armory.Step(c.k) + 1 : Armory.Step(c.k);
		// the best two stand among the styles already
		Batch(Guilds.Charms(guild, step, 7).Skip(2).Select(t => { int seed = note++; return (Func<float, Block>)(w => new Stranger(t, seed, w)); }), "GuildCharms", false, new[] { 208f, 230, 260, 300 });
	}
}
