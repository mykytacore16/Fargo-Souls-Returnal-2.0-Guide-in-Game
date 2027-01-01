using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>What a choice is good for: damage, defense, speed or everything at once.</summary>
internal static class Aim
{
	public static Color Ink(string k) => k switch { "D" => Book.Red, "S" => Book.Green, "M" => new Color(34, 78, 146), _ => Book.Accent };
	/// <summary>Word in a crooked box, like a stamp. Returns its width.</summary>
	public static float Stamp(string k, float x, float y, int seed, float s = .72f)
	{
		string t = FargoGuide.T("Aim_" + k);
		float w = Book.Width(t, s);
		Book.Text(t, x + 6, y, s, Ink(k));
		Book.Frame(x + 1, y - 1, w + 10, 23.5f * s, Ink(k), 1.3f, seed);
		return w + 14;
	}
}

/// <summary>A set of armor on the player's own character, what it gives and where its parts come from.</summary>
internal class ArmorCard : Block
{
	private readonly int[] parts;
	private readonly float suit;
	private readonly int seed;
	private readonly string aim;
	private readonly List<string> name, text, from;
	private const float Doll = 92, NS = .96f, TS = .86f, FS = .78f;
	private readonly float nl = NS * 22.5f, tl = TS * 23, fl = FS * 23;

	public override IEnumerable<int> Things => parts;

	public ArmorCard(ArmorSet s, string aim, int seed, float w)
	{
		this.aim = aim;
		this.seed = seed;
		W = w;
		parts = s.p.Select(GuideData.Item).ToArray();
		int l = FargoGuide.Russian ? 0 : 1;
		float tw = W - Doll - 8;
		name = Fit(s.n[l], tw, NS);
		text = Fit(s.t[l], tw, TS);
		from = Fit(s.w?[l] ?? "", tw, FS);
		suit = Book.Suit(parts, 51);
		H = Math.Max(148, 21 + name.Count * nl + 6 + text.Count * tl + 4 + 54 + from.Count * fl + 4);
		Tilt = Lean(seed, .014f);
	}

	public override void Draw(float x, float y)
	{
		Book.Blot(x - 6, y + 8, Doll + 8, 128, seed, .40f);
		for (int i = 0; i < 3; i++)
			Book.Line(new[] { new Vector2(x + 12 + i * 5, y + 132 + i * 4), new Vector2(x + Doll - 12 - i * 9, y + 131 + i * 4) }, Book.Ink * (.6f - i * .12f), 1.7f, seed + i);
		Book.Hero(x + Doll / 2 - 2, y + 132, 2.1f, parts);
		float tx = x + Doll + 6, ty = y;
		Aim.Stamp(aim, tx, ty, seed);
		ty += 21;
		Text(name, tx, ty, NS, nl, Book.Accent);
		Book.Under(tx, ty + name.Count * nl + 1, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.6f, seed);
		ty += name.Count * nl + 6;
		Text(text, tx, ty, TS, tl, Book.Ink);
		ty += text.Count * tl + 4;
		for (int i = 0; i < parts.Length; i++)
			Book.Thing(parts[i], tx + i * 56, ty, 52, 50, max: 1.5f, same: suit);
		Text(from, tx, ty + 54, FS, fl, Book.Faded);
	}
}

/// <summary>Short note: the thing, why to take it and where it is.</summary>
internal class Pick : Block
{
	private readonly int[] t;
	private readonly int seed;
	private readonly bool right;
	private readonly List<string> name, why, from, kind;
	private const float Box = 44, NS = .90f, TS = .82f, FS = .75f, KS = .78f;
	private readonly float nl = NS * 22, tl = TS * 22.5f, fl = FS * 22.5f, kl = KS * 22.5f;
	/// <summary>Width of the picture, and how far the words stand below it when a long weapon lies above them.</summary>
	private readonly float mark, lie, down, tw;

	public override IEnumerable<int> Things => t.Take(1);

	/// <param name="brief">Without the line that says where to get it.</param>
	/// <param name="same">Another thing that comes from the very same place, its note has already told the way.</param>
	public Pick(int[] t, int seed, float w, bool brief = false, int same = 0)
	{
		this.t = t;
		this.seed = seed;
		W = w;
		right = seed % 3 == 1;
		lie = Book.Wide(t[0], Box);
		if (lie > Box && W < 262)
			(lie, down) = (Math.Min(W * .66f, 132), 46);
		tw = down > 0 ? W : W - lie - 8;
		name = Fit(Lang.GetItemNameValue(t[0]), tw, NS);
		kind = Fit(Info.Kind(t[0]), tw, KS);
		why = Fit(Info.Effect(t[0]), tw, TS);
		// what can be crafted now is not described by a boss that drops it much later
		bool made = GuideData.ByType.TryGetValue(t[0], out var e) && e.cr == 1 || GuideData.Source(t[0]) == null && GuideData.Recipes(t[0]).Count > 0;
		from = brief ? new() : Fit(made ? Info.Parts(t[0]) : same > 0 ? FargoGuide.T("A2Same", Lang.GetItemNameValue(same)) : Info.Short(GuideData.Source(t[0])), tw, FS);
		// the picture, the effect and the way belong to one thing, the others are only named
		if (t.Length > 1)
			from.AddRange(Fit(FargoGuide.T("A2Instead", string.Join(", ", t.Skip(1).Take(3).Select(Lang.GetItemNameValue).Distinct())), tw, FS));
		mark = Purpose.High(t[0], tw);
		H = Math.Max(Box + 4, down + name.Count * nl + kind.Count * kl + mark + why.Count * tl + from.Count * fl + 3) + 3;
		Tilt = Lean(seed, .02f);
	}

	public override void Draw(float x, float y)
	{
		float ix = right ? x + W - lie : x, tx = right || down > 0 ? x : x + lie + 8;
		if (seed % 4 == 0)
			Book.Blot(ix - 5, y - 3, lie + 10, Box + 8, seed, .30f);
		Book.Thing(t[0], ix, y, lie, down > 0 ? 42 : Box, max: 1.7f);
		y += down;
		Text(name, tx, y - 1, NS, nl, Book.Accent);
		if (seed % 3 != 0)
			Book.Under(tx, y + name.Count * nl - 1, Book.Width(name[^1], NS), Book.Accent * .8f, 1.3f, seed);
		float ty = y + name.Count * nl + 1;
		Text(kind, tx, ty, KS, kl, Book.Teal);
		ty += kind.Count * kl;
		Purpose.Row(t[0], tx, ty, tw, seed);
		ty += mark;
		for (int i = 0; i < why.Count; i++)
			Book.Text(why[i], tx + (i * 5 + seed) % 4, ty + i * tl, TS, Book.Ink);
		Text(from, tx, ty + why.Count * tl, FS, fl, Book.Faded);
	}
}

internal static partial class Pages
{
	private static readonly float[] cards = { 300, 326, 360, 430 }, picks = { 196, 208, 224, 250, 290 };

	/// <summary>Everything worth wearing and holding before this fight. Fargo things go first, the rest is what the official wiki advises for this stage.</summary>
	/// <summary>The page where the gear of the chosen class begins: what to wear, or else the first armor or weapons.</summary>
	internal static int Outfit(List<Page> l)
	{
		int at = l.FindIndex(p => p.Blocks.Any(q => q.b is Wear));
		if (at < 0)
		{
			var heads = new[] { "ArmorChoice", "EvWeapons" }.Select(q => FargoGuide.T(q)).ToHashSet();
			at = l.FindIndex(p => p.Blocks.Any(q => q.b is Titled t && t.Section != null && heads.Contains(t.Section)));
		}
		return Math.Max(0, at);
	}

	private static void Gear(Chapter c, string cls, string guild = null)
	{
		if (guild != null)
		{
			GuildWear(c, guild);
			GuildArms(c, guild);
			GuildCharms(c, guild);
			Trinkets(c, null);
			return;
		}
		Armor(c, cls);
		Arms(c, cls);
		Trinkets(c, cls);
	}

	private static void Armor(Chapter c, string cls)
	{
		if (c.arm == null)
			return;
		var l = cls != null ? c.arm[cls].Select(q => (q[0], q[1])).ToList()
			: c.arm.SelectMany(q => q.Value.Take(1).Select(v => (v[0], q.Key))).GroupBy(q => q.Item1).Select(g => (g.Key, g.Count() > 1 ? "U" : g.First().Key)).ToList();
		Batch(l.Select(q => { int seed = note++; return (Func<float, Block>)(w => new ArmorCard(GuideData.Sets[q.Item1], q.Item2, seed, w)); }), "ArmorChoice", false, cards);
	}

	private static List<int> Types(IEnumerable<string> l) => l.Select(GuideData.Item).Where(t => t > 0).ToList();

	private static void Picks(IEnumerable<int[]> l, string head, bool small = false)
	{
		Batch(l.Select(t => { int seed = note++, same = SameWay(t[0]); return (Func<float, Block>)(w => new Pick(t, seed, w, false, same)); }), head, small, picks);
	}

	/// <summary>
	/// Notes of one section in a free order: whatever still fits goes on the page before a new one is started, so no half of a page stays empty.
	/// The section begins with a short note, it finds a place more easily.
	/// </summary>
	private static void Batch(IEnumerable<Func<float, Block>> all, string head, bool small, float[] widths)
	{
		var l = all.ToList();
		if (l.Count == 0)
			return;
		if (head != null)
		{
			int first = Enumerable.Range(0, Math.Min(3, l.Count)).OrderBy(i => l[i](widths[widths.Length / 2]).H).First();
			Head(head, small, l[first], widths);
			l.RemoveAt(first);
		}
		while (l.Count > 0)
		{
			int i = l.FindIndex(q => Try(q, widths));
			if (i < 0)
				Place(l[i = 0], widths);
			l.RemoveAt(i);
		}
	}

	/// <summary>Weapons: the best for one strong enemy, the best for a crowd, all other sensible ones, and what is still good from earlier chapters.</summary>
	private static void Arms(Chapter c, string cls)
	{
		if (c.wep == null)
			return;
		if (cls == null)
		{
			// two for every class: the best of Fargo and the best of the plain game
			string head = "Weapons";
			foreach (var (k, a) in c.wep)
			{
				var one = Types(a.one);
				var two = one.Where(t => t >= ItemID.Count).Take(1).Concat(one.Where(t => t < ItemID.Count).Take(1)).ToList();
				if (two.Count == 0)
					continue;
				var some = two.Select(t => new[] { t }).ToList();
				if (head != null)
					Picks(Opening(head, "PickClass", "Class" + k, some), null, true);
				else
					Picks(some, "Class" + k, true);
				head = null;
			}
			// for ordinary enemies other weapons are better than for a boss
			var mobs = c.wep.Where(q => q.Key != "summon").SelectMany(q => Types((q.Value.mob ?? new()).Take(2).Concat(q.Value.many.Take(3)).Concat(q.Value.more.Where(m => Purpose.Close(GuideData.Item(m))).Take(2)))).Distinct().Take(12).ToList();
			if (mobs.Count > 0)
				Handful(mobs.Select(t => (new[] { t }, FargoGuide.T("ForMob") + ": " + Purpose.Of(t)?.whyMob)).ToList(), 44, "Crowd");
			Everything(c, null);
			return;
		}
		var set = c.wep[cls];
		// what another boss of this tier gives is advised only when he is beaten
		List<int> Now(IEnumerable<string> q) => Types(q).Where(t => Armory.Open(c, t)).ToList();
		var before = new HashSet<int>();
		foreach (var p in GuideData.Chapters.Take(c.Index))
			if (p.ev == 0 && p.wep != null && p.wep.TryGetValue(cls, out var a))
				before.UnionWith(Types(a.one.Concat(a.many).Concat(a.more).Concat(a.mob ?? new())));
		void Best(List<int> l, string head)
		{
			// new things get a full note with the recipe, old friends a short one
			Batch(l.Select(t =>
			{
				int seed = note++;
				bool old = before.Contains(t) || !GuideData.Craft.Contains(t) && !GuideData.ByType.ContainsKey(t);
				return (Func<float, Block>)(w => old ? new Pick(new[] { t }, seed, w) : new ItemNote(t, w, seed, false));
			}), head, false, new[] { 208f, 216, 238, 268, 310 });
		}
		Best(Now(set.one), cls == "summon" ? "Minions" : "OneTarget");
		var more = Now(set.more);
		var known = Now(set.one.Concat(set.many)).Concat(more).ToHashSet();
		// what has to be held beside the enemy is for hunting, not for a boss; simple swords are cheap and do that well too
		var hunt = cls == "summon" ? new List<int>() : more.Where(Purpose.Close).Concat(Types(set.mob ?? new())).ToList();
		more = more.Except(hunt).ToList();
		Best(Now(set.many).Concat(hunt).Distinct().ToList(), cls == "summon" ? "Whips" : "Crowd");
		Picks(more.Where(t => !before.Contains(t)).Select(t => new[] { t }), "Others");
		var again = more.Where(before.Contains).ToList();
		// already described in an earlier chapter, so only the numbers and what the thing does
		Batch(again.Select(t => { int seed = note++; return (Func<float, Block>)(w => new Pick(new[] { t }, seed, w, true)); }), "StillGood", false, picks);
		Picks(Armory.Won(c, cls).Where(t => !known.Contains(t)).Select(t => new[] { t }), "FromBeaten");
		OtherMods(c, cls);
		Everything(c, cls);
	}

	/// <summary>Accessories by purpose: more damage, more defense or more speed.</summary>
	private static void Trinkets(Chapter c, string cls)
	{
		if (c.acc == null || !c.acc.TryGetValue(cls ?? "all", out var l))
			return;
		var groups = new[] { "D", "S", "M" }.Select(k => (k, all: l[k].Select(g => Types(g).ToArray()).Where(g => g.Length > 0).ToList())).Where(q => q.all.Count > 0).ToList();
		string head = "AccChoice";
		foreach (var (k, all) in groups)
		{
			// the page for everybody tells about the best ones, the rest lies in one heap after them
			var some = all.Take(cls == null ? 3 : 99).ToList();
			if (head != null)
				Picks(Opening(head, "AccText", "More_" + k, some), null, true);
			else
				Picks(some, "More_" + k, true);
			head = null;
		}
		if (cls == null)
			Heap(groups.SelectMany(q => q.all.Skip(3)).Select(g => (g, (string)null)).ToList(), 44, "A2More");
	}
}

/// <summary>To which kind a thing belongs, so that a drawing of the same kind may stand next to it.</summary>
internal static class Kinds
{
	private static readonly Dictionary<int, string> memo = new();
	public static string Of(int type)
	{
		if (memo.TryGetValue(type, out var k))
			return k;
		var i = ContentSamples.ItemsByType[type];
		k = i.headSlot >= 0 && !i.accessory || i.bodySlot >= 0 && !i.accessory || i.legSlot >= 0 && !i.accessory ? "armor"
			: i.wingSlot >= 0 ? "wings" : i.shoeSlot >= 0 ? "boots" : i.shieldSlot >= 0 ? "shield"
			: i.buffType > 0 && i.consumable && Terraria.ID.BuffID.Sets.IsWellFed[i.buffType] ? "food" : i.potion || i.buffType > 0 && i.consumable ? "potion"
			: i.fishingPole > 0 || i.bait > 0 || i.questItem ? "fish"
			: i.damage > 0 && !i.accessory && i.ammo == 0 ? i.CountsAsClass(Terraria.ModLoader.DamageClass.Melee) ? "melee" : i.CountsAsClass(Terraria.ModLoader.DamageClass.Ranged) ? "ranged" : i.CountsAsClass(Terraria.ModLoader.DamageClass.Magic) ? "magic" : i.CountsAsClass(Terraria.ModLoader.DamageClass.Summon) ? "summon" : null
			: i.accessory ? "acc" : null;
		return memo[type] = k;
	}
}
