using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>One thing to wear and, beside it, what may be worn instead. Nobody has to like the same things.</summary>
internal class Swap : Block
{
	private const float Box = 46, NS = .90f, TS = .80f, FS = .72f, Small = 33;
	private readonly int main, seed;
	private readonly List<int> other;
	private readonly List<string> name, tell, from, wait;
	private readonly string[] first;
	public Swap(int main, List<int> other, int seed, float w)
	{
		(this.main, this.other, this.seed, W) = (main, other, seed, w);
		float tw = w - Box - 9 - (other.Count > 0 ? Small * 2 + 42 : 0);
		name = Fit(Lang.GetItemNameValue(main), tw, NS);
		tell = Fit(Info.Effect(main), tw, TS);
		from = Fit(Pages.From(main), tw, FS);
		// an event or a boss comes before this thing
		first = Things.Select(Gate.Word).ToArray();
		string beside = Gate.Page == null ? null : Gate.Word(Gate.Page, other);
		wait = new[] { first[0], beside == null || beside == first[0] ? null : Gate.Word(Gate.Page, other, "FirstSide") }.Where(s => s != null).SelectMany(s => Fit(s, tw, FS + .04f)).ToList();
		H = Math.Max(Math.Max(Box, (other.Count + 1) / 2 * (Small + 3)), name.Count * NS * 22 + tell.Count * TS * 21.5f + (from.Count * FS + wait.Count * (FS + .04f)) * 21.5f + 2) + 9;
	}
	public override IEnumerable<int> Things => other.Prepend(main);
	internal static readonly Color Wait = new(168, 84, 8);
	public override void Draw(float x, float y)
	{
		if (seed % 3 == 0)
			Book.Blot(x - 4, y - 3, Box + 8, Box + 8, seed, .24f);
		Book.Thing(main, x, y, Box, Box, max: 1.7f, first: first[0]);
		float tx = x + Box + 9, ty = y - 2;
		Text(name, tx, ty, NS, NS * 22, Book.Accent);
		ty += name.Count * NS * 22;
		Text(tell, tx, ty, TS, TS * 21.5f, Book.Ink);
		ty += tell.Count * TS * 21.5f;
		Text(from, tx, ty, FS, FS * 21.5f, Book.Faded);
		Text(wait, tx, ty + from.Count * FS * 21.5f, FS + .04f, (FS + .04f) * 21.5f, Wait);
		if (other.Count == 0)
			return;
		float ox = x + W - Small * 2 - 4;
		Book.Text(FargoGuide.T("SwapOr"), ox - 28, y + 7, .78f, Book.Teal);
		for (int i = 0; i < other.Count; i++)
			Book.Thing(other[i], ox + i % 2 * (Small + 3), y + i / 2 * (Small + 3), Small, Small, max: 1.5f, first: first[i + 1]);
	}
}

/// <summary>A bag to be packed: what should be with the player before he goes. What is there already has its tick.</summary>
internal class Bag : Block
{
	private const float Row = 45;
	private readonly List<(int type, string why)> l;
	private readonly List<string>[] name;
	private readonly float[] s;
	private readonly string[] first;
	private readonly int per;
	public Bag(List<(int type, string why)> things, float w)
	{
		(l, W) = (things, w);
		per = w > 400 ? 2 : 1;
		float room = w / per - 84;
		(s, name) = (new float[l.Count], new List<string>[l.Count]);
		first = l.Select(q => Gate.Word(q.type)).ToArray();
		for (int i = 0; i < l.Count; i++)
		{
			string n = Lang.GetItemNameValue(l[i].type);
			s[i] = Math.Min(.90f, .90f * room / Math.Max(1, Book.Width(n, .90f)));
			if (s[i] >= .76f)
				name[i] = new() { n };
			else
			{
				s[i] = .78f;
				name[i] = Fit(n, room, ref s[i], 2);
			}
		}
		H = (l.Count + per - 1) / per * Row + 2;
	}
	public override IEnumerable<int> Things => l.Select(q => q.type);
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float cx = x + i % per * (W / per), cy = y + i / per * Row;
			bool got = Collected.State(new[] { l[i].type }) == Got.Now, two = name[i].Count > 1, on = Book.In(cx, cy, W / per - 8, Row - 4);
			Book.Frame(cx + 1, cy + 9, 21, 21, got ? Book.Teal : Book.Ink, 1.8f, i + 2);
			if (got)
				Book.Over(() => Book.Medal("Done", cx + 13, cy + 17, Color.White));
			Book.Thing(l[i].type, cx + 31, cy, 38, 38, max: 1.7f, tick: first[i] != null, first: first[i]);
			for (int k = 0; k < name[i].Count; k++)
				Book.Text(name[i][k], cx + 77, cy + (two ? -5 + k * 14.5f : 1), s[i], on ? Book.Red : Book.Accent);
			string why = first[i] ?? l[i].why;
			float z = Math.Min(.74f, .74f * (W / per - 84) / Math.Max(1, Book.Width(why, .74f)));
			Book.Text(why, cx + 77, cy + (two ? 25 : 20), z, first[i] != null ? Swap.Wait : Book.Faded);
		}
	}
}

/// <summary>From the pages about the boss to the gear: the emblems of all classes in a row.</summary>
internal class ClassLinks : Block
{
	private readonly List<string> text;
	private const float Cell = 50;
	private readonly int per;
	public ClassLinks(float w)
	{
		W = w;
		text = Fit(FargoGuide.T("GearWhere"), w, .90f);
		per = Math.Max(1, (int)(w / Cell));
		H = text.Count * 20.5f + 8 + (Book.Classes.Length - 2 + per) / per * Cell;
	}
	public override void Draw(float x, float y)
	{
		Text(text, x, y, .90f, 20.5f, Book.Ink);
		y += text.Count * 20.5f + 8;
		// the first tab is no class
		for (int i = 1; i < Book.Classes.Length; i++)
		{
			float cx = x + (i - 1) % per * Cell + Cell / 2, cy = y + (i - 1) / per * Cell + 20;
			bool on = Book.In(cx - 22, cy - 22, 44, 44);
			if (on)
				Book.Ring(cx - 23, cy - 23, 46, 46, Book.Red, 1.8f, i, 1.1f);
			Book.Emblem(Book.Classes[i], cx, cy, on ? 36 : 33);
			if (!on)
				continue;
			Book.Whisper(Guilds.Title(Book.Classes[i]));
			if (Book.Clicked())
			{
				SoundEngine.PlaySound(SoundID.MenuTick);
				Book.Choose(i);
			}
		}
	}
}

internal static partial class Pages
{
	/// <summary>A recipe is the usual way to this thing, nobody drops or sells it.</summary>
	internal static bool Usually(int t) => !Armory.Ours(t) ? GuideData.Recipes(t).Count > 0 : GuideData.ByType.TryGetValue(t, out var e) && e.cr == 1 || GuideData.Source(t) == null && GuideData.Recipes(t).Count > 0;

	/// <summary>Where a thing comes from, in a few words.</summary>
	internal static string Whence(int t)
	{
		if (!Armory.Ours(t))
			return Armory.Way(t);
		return Usually(t) ? Info.Parts(t) : GuideData.Source(t) is { Length: > 0 } s ? Info.Short(s) : Armory.Way(t);
	}

	/// <summary>The same, with the name of the one who drops it: the words alone often tell only how to call him.</summary>
	internal static string From(int t)
	{
		string s = Whence(t);
		if (Armory.Ours(t) && Origin.Found(t) == null && !(GuideData.ByType.TryGetValue(t, out var e) && e.cr == 1) && GuideData.Recipes(t).Count == 0 && Sources.Drops(t) is { Count: > 0 and < 4 } l && Lang.GetNPCNameValue(l[0].npc) is { Length: > 0 } who && !s.Contains(who))
			return FargoGuide.T("AutoDrop", who) + ". " + s;
		return s;
	}

	/// <summary>
	/// The chapter an event is measured by: the first one after the boss that opens it, so his gifts are at hand already.
	/// The eclipse may come after one mechanical boss, but the book sends there only after Plantera.
	/// </summary>
	private static Chapter Measure2(Chapter c)
	{
		if (c.ev != 1)
			return c;
		string a = c.after?.Split(',')[0];
		return GuideData.Chapters.Find(q => q.ev == 0 && (a == null ? q.k == "eye" : a == "mech" ? q.k == "golem" : Armory.Step(q.k) > Armory.Step(a))) ?? GuideData.Chapters.Find(q => q.k == "prime");
	}

	private static (Chapter c, List<Page> l, HashSet<int> set) soon;
	private static bool passed;
	/// <summary>Somebody was beaten since: what his loot opens has to be counted anew.</summary>
	internal static void Recount() => soon = default;
	internal static bool Ready(Chapter c, int t)
	{
		if (ItemID.Sets.Deprecated[t])
			return false;
		if (c.k is "start" or "hm")
			return Armory.Level(t) <= Armory.Step(c.k);
		// asked for thousands of things in a row, and every build begins with a new list of pages
		if (soon.c != c || soon.l != pages)
			(soon, passed) = ((c, pages, Armory.Early(c)), Progress.Done(c));
		// a chapter that lies behind is not filled with the loot of everybody who was beaten since
		return Armory.Level(t) < Armory.Step(c.k) || (Progress.Tier(c.k).Length > 0 || !passed) && soon.set.Contains(t);
	}

	// ---------- the bag ----------
	private static readonly int[] arena = { ItemID.WoodPlatform, ItemID.Campfire, ItemID.HeartLantern, ItemID.HoneyBucket };

	/// <summary>What everybody should have with him, whatever he fights with: the call, tools for the way, potions and things for the arena.</summary>
	private static List<(int type, string why)> Packed(Chapter c)
	{
		var all = ContentSamples.ItemsByType.Values.Where(i => i.type > 0 && Armory.Ours(i.type) && Ready(c, i.type) && (i.pick > 0 || i.wingSlot > 0 || i.shoot > 0 && Main.projHook[i.shoot] || i.buffType > 0 && Main.lightPet[i.buffType]) && Gate.Possible(Gate.Page, c, i.type)).OrderBy(i => Gate.Word(i.type) == null ? 0 : 1).ToList();
		// a good thing at hand is worth more than a better one behind a boss
		static int Waits(Item i) => Gate.Word(i.type) == null ? 0 : 1;
		var l = new List<(int, string)>();
		void Add(IEnumerable<int> t, Func<int, string> why) => l.AddRange(t.Where(q => q > 0 && l.All(o => o.Item1 != q)).Select(q => (q, why(q))));
		Add((c.k == "champ" ? new[] { "FargowiltasSouls/SigilOfChampions" } : c.b.Where(b => !b.Mini).SelectMany(b => b.it)).Select(GuideData.Item).Where(t => t > 0 && !ItemID.Sets.BossBag[t]).Take(1), _ => FargoGuide.T("BagCall"));
		Add(all.Where(i => i.pick > 0).OrderBy(Waits).ThenByDescending(i => i.pick).ThenBy(i => i.useTime).Take(1).Select(i => i.type), t => FargoGuide.T("BagPick", ContentSamples.ItemsByType[t].pick));
		Add(all.Where(i => i.shoot > 0 && Main.projHook[i.shoot]).Where(i => i.type is not (ItemID.BatHook or ItemID.CandyCaneHook)).OrderBy(Waits).ThenByDescending(i => Armory.Level(i.type)).ThenByDescending(i => i.rare).Take(1).Select(i => i.type), _ => FargoGuide.T("BagHook"));
		Add(all.Where(i => i.wingSlot > 0).OrderBy(Waits).ThenByDescending(i => ArmorIDs.Wing.Sets.Stats[i.wingSlot].FlyTime).Take(1).Select(i => i.type), _ => FargoGuide.T("BagWings"));
		Add(all.Where(i => i.buffType > 0 && Main.lightPet[i.buffType]).OrderBy(Waits).ThenByDescending(i => Armory.Level(i.type)).ThenByDescending(i => i.rare).Take(1).Select(i => i.type), _ => FargoGuide.T("BagLight"));
		Add(Potions(c, "none"), t => FargoGuide.T(ContentSamples.ItemsByType[t].healLife > 0 ? "BagHeal" : "BagBuff"));
		Add(arena.Where(t => Ready(c, t)), t => FargoGuide.T(t == ItemID.WoodPlatform ? "BagRows" : "BagNear"));
		return l;
	}

	private static void Packing(Chapter c)
	{
		var l = Packed(c);
		Head("Pack", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("PackText"), .88f, Book.Faded, w), new Bag(l, w) }, 6), 424);
	}

	// ---------- gear in three styles ----------
	private static Dictionary<(string, string), List<int>> pool;
	private static readonly Dictionary<int, HashSet<int>> inside = new();

	/// <summary>Every accessory that the book advises anywhere for this class and this purpose.</summary>
	private static List<int> Known(string cls, string k)
	{
		pool ??= new();
		if (pool.TryGetValue((cls, k), out var l))
			return l;
		return pool[(cls, k)] = GuideData.Chapters.Where(q => q.ev == 0 && q.acc != null).SelectMany(q => new[] { cls, "all" }.Where(q.acc.ContainsKey).SelectMany(o => q.acc[o][k])).SelectMany(g => Types(g)).Distinct().ToList();
	}

	/// <summary>Accessories that are parts of this one, also parts of parts.</summary>
	private static HashSet<int> Inside(int t, int depth = 0)
	{
		if (inside.TryGetValue(t, out var l))
			return l;
		l = new();
		if (depth < 4)
			foreach (var r in GuideData.Recipes(t).Take(2))
				foreach (var q in r.requiredItem)
					if (ContentSamples.ItemsByType[q.type].accessory && l.Add(q.type))
						l.UnionWith(Inside(q.type, depth + 1));
		if (depth == 0)
			inside[t] = l;
		return l;
	}

	private static readonly (string k, string title)[] styles = { ("S", "StyleSafe"), ("M", "StyleMove"), ("D", "StyleHit") };

	/// <summary>What the figure at the beginning of the tab wears.</summary>
	private static HashSet<int> worn = new();
	/// <summary>Good for fishing, useless in a fight.</summary>
	private static int angler => GuideData.Item("FargowiltasSouls/AnglerEnchant");

	/// <summary>Only wings take the place of wings, and only boots that of boots.</summary>
	private static bool Like(int a, int b) => Kinds.Of(a) is var x && Kinds.Of(b) is var y && (x == y || x is not ("wings" or "boots") && y is not ("wings" or "boots"));

	/// <summary>Three ways to dress for the same fight. Every thing has others beside it that may take its place, and what is left is for those who like to try.</summary>
	private static void Styles(Chapter c, string cls)
	{
		string key = cls != null && c.acc != null && c.acc.ContainsKey(cls) ? cls : "all";
		if (c.acc == null || !c.acc.TryGetValue(key, out var own))
			return;
		// more minions are of use to nobody else
		bool Minions(int t) => Book.Class != "summon" && t is ItemID.PygmyNecklace or ItemID.NecromanticScroll or ItemID.PapyrusScarab or ItemID.HerculesBeetle or ItemID.SummonerEmblem;
		bool Gloves(int t) => Book.Class != "melee" && t is ItemID.FeralClaws or ItemID.PowerGlove or ItemID.MechanicalGlove or ItemID.FireGauntlet or ItemID.BerserkerGlove or ItemID.TitanGlove;
		// by the end of the game nobody needs the jump out of a bottle
		int now = Armory.Step(c.k);
		bool Young(int t) => now < 9 || Armory.Level(t) + 9 >= now;
		bool Fits(int t) => !Minions(t) && !Gloves(t) && (!GuideData.ByType.TryGetValue(t, out var e) || e.Fits(Book.Class));
		// what nobody can have on this stage stays away, what only needs an event before it gets its sign
		bool Can(int t) => Gate.Possible(Gate.Page, c, t) && !Gate.Prize(Gate.Page, t);
		var groups = styles.ToDictionary(s => s.k, s => own[s.k].Select(g => Types(g).Where(t => c.k is "start" or "hm" || Armory.Open(c, t)).Where(Can).ToList()).Where(g => g.Count > 0).Select(g => Gate.Sort(Gate.Page, g)).ToList());
		if (Guilds.Is(Book.Class))
			groups["D"].InsertRange(0, Guilds.Charms(Book.Class, c.k is "start" or "hm" ? Armory.Step(c.k) + 1 : Armory.Step(c.k), 2).Select(t => new List<int> { t }));
		var shown = groups.Values.SelectMany(g => g).SelectMany(g => g).ToHashSet();
		var every = styles.SelectMany(s => Known(key, s.k)).Where(t => Ready(c, t) && Fits(t) && Can(t)).ToHashSet();
		// a part of something better that can be had already is no advice any more
		var old = every.Concat(shown).SelectMany(t => Inside(t)).ToHashSet();
		// what the boss himself gives, and what is made of it, never stands here: it cannot be had before him
		var left = new List<int>();
		var used = new HashSet<int>();
		foreach (var (k, title) in styles)
		{
			var mine = groups[k];
			var spare = mine.Skip(5).SelectMany(g => g).Concat(Known(key, k).Where(t => every.Contains(t) && !shown.Contains(t) && !old.Contains(t) && !used.Contains(t)).OrderBy(t => Gate.Word(t) == null ? 0 : 1).ThenByDescending(Armory.Level)).Distinct().ToList();
			var rows = new List<(int main, List<int> other)>();
			// the first chapters know few things by name: the best of the others stand in their own rows, not all in one corner
			mine = mine.Take(5).ToList();
			while (mine.Count < 3 && spare.FindIndex(t => Young(t) && (Kinds.Of(t) is not ("wings" or "boots") || mine.All(g => Kinds.Of(g[0]) != Kinds.Of(t)))) is >= 0 and var next)
			{
				mine.Add(new() { spare[next] });
				spare.RemoveAt(next);
			}
			foreach (var g in mine)
			{
				// nobody wears two pairs of boots: the second one may only replace the first
				if (Kinds.Of(g[0]) is "wings" or "boots" && rows.FindIndex(r => Kinds.Of(r.main) == Kinds.Of(g[0])) is >= 0 and var twin)
				{
					rows[twin].other.InsertRange(0, g.Where(t => !rows[twin].other.Contains(t)).Take(4));
					rows[twin].other.RemoveRange(Math.Min(4, rows[twin].other.Count), Math.Max(0, rows[twin].other.Count - 4));
					continue;
				}
				if (rows.Count == 4)
				{
					left.Add(g[0]);
					continue;
				}
				string kind = Kinds.Of(g[0]);
				var other = g.Skip(1).Where(t => Like(t, g[0])).ToList();
				spare.InsertRange(0, g.Skip(1).Where(t => !Like(t, g[0])));
				foreach (int t in spare.Where(t => Kinds.Of(t) == kind && !g.Contains(t)).ToList())
					if (other.Count < 4)
					{
						other.Add(t);
						spare.Remove(t);
					}
				rows.Add((g[0], Gate.Sort(Gate.Page, other.Take(4))));
			}
			left.AddRange(spare);
			if (rows.Count == 0)
				continue;
			int seed = note;
			note += 6;
			int n = rows.Count;
			Block All(float w) => new Pile(new Block[] { new TextBlock(FargoGuide.T(title + "Text"), .88f, Book.Faded, w) }.Concat(rows.Take(n).Select((r, i) => (Block)new Swap(r.main, r.other, seed + i, w))).ToArray(), 5);
			while (n > 1 && All(424).H > 405)
				n--;
			// what had no room is the first to be offered at the end
			left.InsertRange(0, rows.Skip(n).Select(r => r.main));
			used.UnionWith(rows.Take(n).SelectMany(r => r.other.Prepend(r.main)));
			Head(title, All, 424);
		}
		// enchantments and other things of Fargo that no list mentions
		var more = GuideData.Items.Where(e => e.c is "ench" or "acc" or "eternity" && e.Fits(Book.Class) && e.Type > 0 && ContentSamples.ItemsByType[e.Type].accessory && Ready(c, e.Type) && !old.Contains(e.Type) && Can(e.Type)).Select(e => e.Type).OrderBy(t => Gate.Word(t) == null ? 0 : 1).ThenByDescending(Armory.Level);
		var rest = left.Concat(more).Distinct().Where(t => !used.Contains(t) && !worn.Contains(t) && !old.Contains(t) && Young(t) && t != angler && (!shown.Contains(t) || left.Contains(t))).Take(12).ToList();
		if (rest.Count == 0)
			return;
		int from = note;
		note += rest.Count;
		int m = rest.Count;
		Block Tries(float w) => new Pile(new Block[] { new TextBlock(FargoGuide.T("StyleMoreText"), .88f, Book.Faded, w), new Grid(rest.Take(m).Select((t, i) => (Func<float, Block>)(z => new Kin(new[] { t }, Info.Effect(t), from + i, z, true))), w) }, 6);
		while (m > 2 && Tries(424).H > 405)
			m--;
		Head("StyleMore", Tries, 424);
	}

	/// <summary>The tab of a class: only what to wear, to drink and to fight with. Everything about the boss himself stands on the first tab.</summary>
	private static List<Page> Dressed(Chapter c)
	{
		string guild = Guilds.Is(Book.Class) ? Book.Class : null, cls = guild != null ? null : Book.Class;
		var at = Measure2(c);
		// numbers of creatures belong to the first tab
		mobs.Clear();
		New(0);
		var h = new Heading(Guilds.Title(Book.Class), .66f, 5 + c.Index);
		Put(h, R(0, 14), 2);
		sheet.Mark(0, 0, Page.Width, h.H + 6);
		floor = h.H + 10;
		last = Vector2.Zero;
		Place(w => new TextBlock(FargoGuide.T(c.ev == 1 ? "GearEvent" : c.k == "champ" ? "GearMany" : c.b.Any(b => !b.Mini) ? "GearAgainst" : "GearStage", c.Name), .96f, Book.Ink, w), 400);
		// the best healing potions are made of what the pillars drop
		var drinks = Potions(at, Book.Class).Select(t => t == ItemID.SuperHealingPotion && c.k == "ev_lunar" ? ItemID.GreaterHealingPotion : t).ToList();
		Head("Potions", w => new Shelf(drinks, w), 240, 300);

		// gear for the fight in six hands: first one thing of every kind, then the second ones
		var rec = at.rec ?? new();
		string[] cats = guild != null ? new[] { "combat", "movement" } : new[] { "combat", cls, "movement" };
		var groups = cats.Where(rec.ContainsKey).Select(q => (q, sets: rec[q].Select(g => Gate.Sort(c, g.Select(GuideData.Item).Where(t => t > 0 && !Gate.Prize(c, t))).ToArray()).Where(g => g.Length > 0).ToList())).ToList();
		var all = Enumerable.Range(0, 12).SelectMany(i => groups.Where(g => g.sets.Count > i).Select(g => (g.q, g.sets[i]))).ToList();
		// six hands never stay empty: what Fargo does not mention is taken from the official wiki
		if (all.Count < 6 && at.acc != null)
			foreach (string k in new[] { "D", "S", "M", "D", "S", "M", "S", "D", "S", "D", "M", "M", "M" })
				if (all.Count < 6 && at.acc[cls ?? "all"][k].Select(g => Types(g).Where(t => !Gate.Prize(c, t)).ToArray()).FirstOrDefault(g => g.Length > 0 && all.All(q => !q.Item2.Intersect(g).Any())) is { } add)
					all.Add((k == "M" ? "movement" : k == "D" && cls != null ? cls : "combat", add));
		if (Gate.Word(c, all.Take(6).Select(q => q.Item2[0]), "FirstSide") is { } wait)
			Place(w => new TextBlock(wait, .86f, Swap.Wait, w), 240, 300);
		worn = all.Take(6).Select(q => q.Item2[0]).ToHashSet();
		if (all.Count > 0)
		{
			New(0);
			Put(new Wear(all.Take(6).ToList(), rng.Next(1000), theme), 0, 0);
			sheet.Mark(0, 0, Page.Width, Page.Height);
		}
		Styles(at, cls);
		if (c.ev == 1)
		{
			if (RoadMap.Of(c.k) is { } plan && cls != null)
				Armed(plan, cls);
			if (guild != null)
				GuildArms(at, guild, "EvWeapons", 4);
			return End();
		}
		if (guild != null)
		{
			GuildWear(c, guild);
			GuildArms(c, guild);
			GuildCharms(c, guild);
		}
		else
		{
			Armor(c, cls);
			Arms(c, cls);
		}
		return End();
	}
}
