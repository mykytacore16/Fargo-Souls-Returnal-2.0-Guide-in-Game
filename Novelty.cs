using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>A short line of the list of new things: picture, name and what it does.</summary>
internal class Line2 : Block
{
	private const float Box = 34, NS = .84f, TS = .74f;
	private readonly int type;
	private readonly bool old;
	private readonly List<string> name, tell, wait;
	private readonly string first;
	public Line2(int type, bool old, float w)
	{
		(this.type, this.old, W) = (type, old, w);
		float tw = w - Box - 9;
		name = Fit(Lang.GetItemNameValue(type), tw, NS);
		tell = Fit(About2(type), tw, TS);
		first = Gate.Word(type);
		wait = first == null ? new() : Fit(first, tw, TS);
		H = Math.Max(Box, (name.Count * NS + (tell.Count + wait.Count) * TS) * 21.5f) + 3;
	}

	private static string About2(int type)
	{
		string kind = Info.Kind(type), say = Info.Effect(type);
		// a whole story has its own page
		if (say.Length > 92)
		{
			int cut = new[] { say.IndexOf(". ", 18), say.IndexOf("; ", 18) }.Where(q => q > 0).DefaultIfEmpty(-1).Min();
			say = cut is > 0 and < 100 ? say[..cut] : say.LastIndexOf(", ", 92) is > 24 and var at ? say[..at] : say;
		}
		string all = kind.Length > 0 && say.Length > 0 ? kind + ". " + say : kind + say;
		return all.Length > 0 ? all : Pages.Whence(type);
	}
	public override IEnumerable<int> Things => new[] { type };
	public override void Draw(float x, float y)
	{
		Book.Thing(type, x, y, Box, Box, max: 1.6f, first: first);
		var (a, b) = old ? (Book.Faded, Book.Faded * .85f) : (Book.Accent, Book.Ink);
		Text(name, x + Box + 9, y - 2, NS, NS * 21.5f, a);
		Text(tell, x + Box + 9, y - 2 + name.Count * NS * 21.5f, TS, TS * 21.5f, b);
		Text(wait, x + Box + 9, y - 2 + (name.Count * NS + tell.Count * TS) * 21.5f, TS, TS * 21.5f, Swap.Wait);
	}
}

internal static partial class Pages
{
	/// <summary>The second tab: everything that has become possible on this stage, as a plain list.</summary>
	internal const string New2 = "new";

	private static readonly (string key, Func<Item, bool> which)[] departments =
	{
		// a music box is an accessory as well, but nobody fights with it
		("NewAcc", i => i.accessory && !i.vanity && i.wingSlot <= 0 && i.createTile < 0 && i.type != ItemID.MusicBox),
		("NewArms", i => Armory.Class(i.type) != null),
		("NewArmor", i => i.headSlot >= 0 && !i.vanity && !i.accessory && i.defense > 0),
		("NewTools", i => i.wingSlot > 0 || i.pick > 0 || i.hammer > 0 && i.damage > 0 || i.shoot > 0 && Main.projHook[i.shoot] || i.mountType >= 0 && !MountID.Sets.Cart[i.mountType] || i.buffType > 0 && Main.lightPet[i.buffType]),
		("NewBrew", i => i.consumable && (i.healLife > 0 || i.healMana > 0 || i.buffType > 0 && !Main.debuff[i.buffType])),
	};

	/// <summary>Weaker than what is at hand by now: a part of something better, or a weapon and a tool of long ago.</summary>
	private static bool Past(int t, int step, HashSet<int> parts, int pick)
	{
		var i = ContentSamples.ItemsByType[t];
		return parts.Contains(t) || i.pick > 0 && i.pick < pick || Armory.Level(t) + (Armory.Class(t) != null || i.headSlot >= 0 ? 2 : 5) < step;
	}

	private static List<Page> Novelties(Chapter c)
	{
		fill = false;
		var at = Measure2(c);
		int x = Armory.Step(at.k), from = at.k is "start" ? 0 : at.k == "hm" ? Armory.Step("wof") : GuideData.Chapters.Take(GuideData.Bosses).Select(q => Armory.Step(q.k)).Where(q => q < x).DefaultIfEmpty(0).Max();
		var all = ContentSamples.ItemsByType.Values.Where(i => i.type > 0 && !i.questItem && !(Armory.Ours(i.type) && Armory.Guessed(i.type)) && Ready(at, i.type) && Lang.GetItemNameValue(i.type).Length > 0 && departments.Any(d => d.which(i)) && Gate.Possible(c, at, i.type)).ToList();
		// what the book advises for this very fight is never called weak
		var advised = (at.acc?.Values.SelectMany(q => q.Values) ?? Enumerable.Empty<List<List<string>>>()).SelectMany(g => g).SelectMany(g => Types(g)).Concat((at.rec?.Values.SelectMany(g => g).SelectMany(g => g) ?? Enumerable.Empty<string>()).Select(GuideData.Item)).ToHashSet();
		var parts = styles.SelectMany(s => Known("all", s.k)).Where(t => Ready(at, t)).SelectMany(t => Inside(t)).Where(t => !advised.Contains(t)).ToHashSet();
		int pick = all.Where(i => Armory.Ours(i.type)).Select(i => i.pick).DefaultIfEmpty(0).Max();
		New(0);
		var h = new Heading(FargoGuide.T("NewTitle"), .66f, 9);
		Put(h, 8, 2);
		sheet.Mark(0, 0, Page.Width, h.H + 4);
		floor = h.H + 6;
		last = Vector2.Zero;
		Place(w => new TextBlock(FargoGuide.T("NewText", c.Name), .88f, Book.Ink, w), 424);
		floor = last.Y + pages[^1].Blocks[^1].b.H + 8;
		var taken = new HashSet<int>();
		var behind = new List<(string key, List<int> l)>();
		foreach (var (key, which) in departments)
		{
			var mine = all.Where(i => !taken.Contains(i.type) && which(i)).Select(i => i.type).ToList();
			taken.UnionWith(mine);
			int Order(int t) => (Collected.State(new[] { t }) == Got.Craftable ? 0 : 4) + (Gate.Word(t) == null ? 0 : 2) + (Armory.Ours(t) ? t >= ItemID.Count ? 0 : 1 : 2);
			var fresh = mine.Where(t => Armory.Level(t) >= from).OrderBy(Order).ThenByDescending(t => ContentSamples.ItemsByType[t].rare).ThenByDescending(t => Armory.Class(t) != null ? Armory.Power(t) : 0).ToList();
			// what was got on an earlier stage has left the list, the rest may still be made
			behind.Add((key, mine.Where(t => Armory.Level(t) < from && Armory.Ours(t) && Collected.State(new[] { t }) is Got.No or Got.Craftable && (GuideData.Recipes(t).Count > 0 || ContentSamples.ItemsByType[t].accessory))
				.OrderBy(t => Collected.State(new[] { t }) == Got.Craftable ? 0 : 1).ThenByDescending(Armory.Level).ThenByDescending(t => ContentSamples.ItemsByType[t].rare).ToList()));
			List(fresh, key, false);
		}
		foreach (var (key, l) in behind)
			List(l.Where(t => !Past(t, x, parts, pick)).ToList(), "Old" + key, false);
		// weak by now, but some of it is still a part of something: it stands at the very end
		List(behind.SelectMany(q => q.l).Where(t => Past(t, x, parts, pick)).ToList(), "NewOld", true);
		if (pages.Count % 2 == 1)
			pages.Add(new Page());
		return pages;

		void List(List<int> l, string head, bool back)
		{
			for (int i = 0; i < l.Count;)
			{
				// the whole rest of the paper belongs to the list
				float room = Page.Height - 4 - floor - (i == 0 ? 36 : 0);
				if (room < (i == 0 ? 110 : 62))
				{
					New(0);
					(floor, last) = (0, Vector2.Zero);
					continue;
				}
				int n = 0;
				float left = 0, right = 0;
				const float w = 205;
				var made = new List<Block>();
				while (i + n < l.Count)
				{
					var b = new Line2(l[i + n], back, w);
					ref float side = ref (left <= right ? ref left : ref right);
					if (side + b.H > room)
						break;
					side += b.H + 7;
					made.Add(b);
					n++;
				}
				if (n == 0 && floor > 0)
				{
					New(0);
					(floor, last) = (0, Vector2.Zero);
					continue;
				}
				// higher than the paper: the list has to go on all the same
				if (n == 0)
				{
					made.Add(new Line2(l[i], back, w));
					n = 1;
				}
				Block grid = new Grid(made.Select(q => (Func<float, Block>)(_ => q)), 424);
				int seed = i + head.Length;
				Block b2 = i == 0 ? new Titled(new Heading(FargoGuide.T(head), .42f, seed, 424), grid, seed) : grid;
				Put(b2, 4, floor);
				sheet.Mark(0, floor, Page.Width, b2.H + 6);
				floor += b2.H + 12;
				i += n;
			}
		}
	}

	/// <summary>A page for everybody: what keeps alive and what moves, whatever one fights with.</summary>
	private static void ForAll(Chapter c)
	{
		if (c.acc == null || !c.acc.TryGetValue("all", out var own))
			return;
		var rows = new List<(int main, List<int> other, string k)>();
		foreach (var (k, n) in new[] { ("S", 2), ("M", 2), ("D", 1) })
			rows.AddRange(own[k].Select(g => Gate.Sort(Gate.Page, Types(g).Where(t => Armory.Open(c, t) && Gate.Possible(Gate.Page, c, t)))).Where(g => g.Count > 0).Take(n).Select(g => (g[0], g.Skip(1).Where(t => Like(t, g[0])).Take(4).ToList(), k)));
		if (rows.Count == 0)
			return;
		// beside every thing stand others of its kind that may take its place
		var taken = rows.SelectMany(r => r.other.Prepend(r.main)).ToHashSet();
		var spare = styles.SelectMany(s => Known("all", s.k)).Distinct().Where(t => !taken.Contains(t) && Ready(c, t) && Gate.Possible(Gate.Page, c, t)).ToList();
		var old = spare.Concat(taken).SelectMany(t => Inside(t)).ToHashSet();
		spare = spare.Where(t => !old.Contains(t)).OrderBy(t => Gate.Word(t) == null ? 0 : 1).ThenByDescending(Armory.Level).ToList();
		foreach (var (main, other, k) in rows)
			foreach (int t in spare.Where(t => Kinds.Of(t) == Kinds.Of(main) && Known("all", k).Contains(t)).Take(4 - other.Count).ToList())
			{
				other.Add(t);
				spare.Remove(t);
			}
		// the second choices are the first to go when there is no room
		rows = rows.GroupBy(r => r.k).SelectMany(g => g.Select((r, i) => (r, i))).OrderBy(q => q.i).Select(q => q.r).ToList();
		int seed = note, m = rows.Count;
		note += rows.Count;
		Block All(float w) => new Pile(new Block[] { new TextBlock(FargoGuide.T("ForAllText"), .88f, Book.Faded, w) }.Concat(rows.Take(m).Select((r, i) => (Block)new Swap(r.main, r.other, seed + i, w))).ToArray(), 5);
		while (m > 1 && All(424).H > 405)
			m--;
		Head("ForAll", All, 424);
	}
}
