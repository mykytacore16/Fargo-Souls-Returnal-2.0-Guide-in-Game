using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Creature that drops the thing: its chance here, what has to be true for it, and the chance in other difficulties.</summary>
internal class Giver : Block
{
	private readonly int npc, seed;
	private readonly List<string> name, note, only;
	private readonly string rate, many;
	private const float Box = 50, S = .92f, L = 21.6f, RS = .98f, NS = .80f, NL = 18.4f;
	private float Left => npc > 0 ? Box + 9 : 0;
	/// <param name="npc">0: any enemy may drop it.</param>
	public Giver(int npc, Drop d, bool eternity, string place, int seed, float w)
	{
		this.npc = npc;
		this.seed = seed;
		float room = w - Left;
		name = Fit(npc > 0 ? Lang.GetNPCNameValue(npc) : FargoGuide.T("SrcAnyone"), room, S);
		rate = Pages.Pct(Odds.Rate(d));
		many = Odds.Amount(d);
		only = Fit(Odds.Only(d, eternity), room, NS);
		note = Fit(When.Up(string.Join(", ", new[] { place, d.Bag ? FargoGuide.T("FromBag") : null, d.When, Odds.Else(d) }.Where(t => !string.IsNullOrEmpty(t)))), room, NS);
		W = Math.Min(w, Left + new[] { name.Max(q => Book.Width(q, S)), Book.Width(rate, RS) + (many.Length > 0 ? 10 + Book.Width(many, S) : 0), only.Concat(note).Select(q => Book.Width(q, NS)).DefaultIfEmpty(0).Max() }.Max() + 4);
		H = Math.Max(npc > 0 ? Box : 0, (name.Count + 1) * L + (only.Count + note.Count) * NL) + 5;
		Tilt = Lean(seed, .014f);
	}
	public override IEnumerable<int> Things => npc > 0 ? new[] { -npc } : Array.Empty<int>();
	public override void Draw(float x, float y)
	{
		bool on = npc > 0 && Book.In(x - 2, y - 2, W + 4, H + 2);
		if (npc > 0)
			Book.Mob(npc, x, y, Box, Box - 2);
		float at = x + Left, ty = y;
		var c = on ? Book.Red : npc > 0 ? Book.Accent : Book.Ink;
		foreach (string q in name)
		{
			Book.Text(q, at, ty, S, c);
			ty += L;
		}
		if (npc > 0)
			Book.Under(at, ty - 2, Book.Width(name[^1], S), c * (on ? 1 : .7f), on ? 2 : 1.2f, seed);
		Book.Text(rate, at, ty, RS, Book.Ink);
		if (many.Length > 0)
			Book.Text(many, at + Book.Width(rate, RS) + 10, ty + 1, S, Book.Faded);
		ty += L;
		Text(only, at, ty, NS, NL, Book.Red);
		Text(note, at, ty + only.Count * NL, NS, NL, Book.Faded);
		if (!on)
			return;
		if (Progress.ChapterOf(npc) is { } boss)
			Book.LeadTo(GuideData.Chapters.FindIndex(q => q.k == boss), name[0]);
		else
			Book.Lead(-npc);
	}
}

/// <summary>Somebody who sells the thing: the price in his own money and when he has it.</summary>
internal class Vendor : Block
{
	private readonly int npc, seed;
	private readonly List<string> name, note;
	private readonly List<(int n, int item)> price;
	private const float Box = 50, S = .92f, L = 21.6f, NS = .80f, NL = 18.4f, Coin = 19;
	public Vendor(Offer o, int seed, float w)
	{
		npc = o.Npc;
		this.seed = seed;
		float room = w - Box - 9;
		name = Fit(Lang.GetNPCNameValue(npc), room, S);
		price = Price.Parts(o.Item).Take(2).ToList();
		note = Fit(When.Up(string.Join(", ", new[] { o.Always ? null : FargoGuide.T("SrcSometimes"), o.When }.Where(t => !string.IsNullOrEmpty(t)))), room, NS);
		W = Math.Min(w, Box + 9 + Math.Max(Math.Max(name.Max(q => Book.Width(q, S)), price.Sum(q => Wide(q.n))), note.Select(q => Book.Width(q, NS)).DefaultIfEmpty(0).Max()) + 4);
		H = Math.Max(Box, name.Count * L + (price.Count > 0 ? L + 2 : 0) + note.Count * NL) + 5;
		Tilt = Lean(seed, .014f);
	}
	private static float Wide(int n) => Book.Width(n.ToString(), S) + Coin + 14;
	public override IEnumerable<int> Things => new[] { -npc };
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x - 2, y - 2, W + 4, H + 2);
		Book.Mob(npc, x, y, Box, Box - 2);
		float at = x + Box + 9, ty = y;
		var c = on ? Book.Red : Book.Accent;
		foreach (string q in name)
		{
			Book.Text(q, at, ty, S, c);
			ty += L;
		}
		Book.Under(at, ty - 2, Book.Width(name[^1], S), c * (on ? 1 : .7f), on ? 2 : 1.2f, seed);
		if (price.Count > 0)
		{
			float px = at;
			foreach (var (n, item) in price)
			{
				Book.Text(n.ToString(), px, ty + 1, S, Book.Ink);
				var t = Measure.Ready(TextureAssets.Item[item]);
				Book.Pixels(t, Main.itemAnimations[item]?.GetFrame(t), px + Book.Width(n.ToString(), S) + 4 + Coin / 2, ty + 12, Coin, Coin, 1.4f);
				px += Wide(n);
			}
			ty += L + 2;
		}
		Text(note, at, ty, NS, NL, Book.Faded);
		if (on)
			Book.Lead(-npc);
	}
}

/// <summary>Small pictures of things and creatures, each with a number under it: who drops it and how often, what lies inside, how much of it is needed.</summary>
internal class Stock : Block
{
	/// <param name="Ids">Things that may stand here, they take turns. A creature is one number with a minus.</param>
	internal record Cell(int[] Ids, string Text, string Sub = null, string Note = null, int Need = 0);
	private readonly List<Cell> l;
	private readonly int per, seed;
	private readonly float size, step, high, x0;
	private const float S = .80f, L = 17.6f;
	public Stock(IEnumerable<Cell> all, float w, float size = 44)
	{
		l = all.ToList();
		this.size = size;
		seed = l.Sum(q => Math.Abs(q.Ids[0]));
		step = Math.Max(size + 10, l.Max(q => Math.Max(Book.Width(q.Text ?? "", S), Book.Width(q.Sub ?? "", S))) + 9);
		int most = Math.Max(1, (int)((w + 8) / step)), rows = (l.Count + most - 1) / most;
		// rows of the same length, never one lonely thing on the last of them
		per = Math.Min(most, (l.Count + rows - 1) / rows);
		high = size + (l.Any(q => q.Text != null) ? L + 1 : 0) + (l.Any(q => q.Sub != null) ? L - 2 : 0) + 9;
		W = Math.Min(w, per * step - 2);
		x0 = (W - per * step) / 2;
		H = rows * high - 3;
		Tilt = Lean(seed, .010f);
	}
	public override IEnumerable<int> Things => l.SelectMany(q => q.Ids);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			var q = l[i];
			int r = i / per, n = Math.Min(per, l.Count - r * per);
			float cx = x + x0 + (per - n) * step / 2 + (i % per + .5f) * step, top = y + r * high;
			if ((i * 7 + seed) % 3 == 0)
				Book.Blot(cx - size * .62f, top - 2, size * 1.24f, size + 4, seed + i, .22f);
			if (q.Ids[0] < 0)
				Book.Mob(-q.Ids[0], cx - size / 2, top, size, size - 1, q.Note);
			else
				Book.Thing(q.Ids, cx - size / 2 + 2, top + 2, size - 4, size - 4, 1, q.Note);
			var c = q.Need > 0 && q.Ids.Sum(Book.Owned) >= q.Need ? Book.Green : Book.Accent;
			if (q.Text != null)
				Book.Text(q.Text, cx - Book.Width(q.Text, S) / 2, top + size, S, c);
			if (q.Sub != null)
				Book.Text(q.Sub, cx - Book.Width(q.Sub, S) / 2, top + size + L - 2, S, Book.Faded);
		}
	}
}

/// <summary>Ingredient of a recipe: the thing, its name and in a few words where it comes from.</summary>
internal class Piece : Block
{
	private readonly int[] t;
	private readonly int n, mob, seed;
	private readonly List<string> name, src;
	/// <param name="quiet">The same words already stand beside another part of this recipe.</param>
	public Piece(Recipe r, Item q, int seed, float w, bool quiet, bool brief)
	{
		this.seed = seed;
		W = w;
		t = GuideData.Variants(r, q.type).Take(14).ToArray();
		n = q.stack;
		name = Fit((t.Length > 1 && r.ProcessGroupsForText(q.type, out string g) ? GuideData.Group(g, t) : q.Name) + (n > 1 ? " ×" + n : ""), W - 64, .92f);
		// "this or that" says already that both will do
		bool both = t.Length == 2 && t.Select(Lang.GetItemNameValue).Distinct().Count(n => string.Join(" ", name).Contains(n)) == 2;
		var (words, who) = both ? ("", 0) : t.Length > 1 ? (FargoGuide.T("AnyOf", GuideData.Variants(r, q.type).Count()), 0) : Pages.Whence(q.type, brief);
		// a long story needs the whole width, the creature stands only beside a short one
		mob = quiet || words.Length > 44 ? 0 : who;
		src = Fit(quiet ? null : words, W - 64 - (mob > 0 ? 44 : 0), .80f);
		H = Math.Max(54, name.Count * 21 + Math.Max(mob > 0 ? 40 : 0, src.Count * 18.4f)) + 6;
		Tilt = Lean(seed, .018f);
	}
	public override IEnumerable<int> Things => t.Length == 1 ? new[] { t[0], -mob } : Array.Empty<int>();
	public override Vector2? Seat(int id) => t.Length == 1 && t[0] == id ? new Vector2(25, 25) : null;
	public override void Draw(float x, float y)
	{
		Book.Blot(x - 5, y - 4, 60, 58, seed, .26f);
		Book.Thing(t, x, y, 50, 50);
		Text(name, x + 64, y - 1, .92f, 21, t.Sum(Book.Owned) >= n ? Book.Green : Book.Ink);
		float ty = y + name.Count * 21;
		if (mob > 0)
		{
			Book.Mob(mob, x + 64, ty, 38, 38);
			Text(src, x + 108, ty + Math.Max(0, (38 - src.Count * 18.4f) / 2), .80f, 18.4f, Book.Faded);
		}
		else
			Text(src, x + 64, ty, .80f, 18.4f, Book.Faded);
	}
}

/// <summary>Where it is made: every station that will do, and how many pieces come out.</summary>
internal class Bench : Block
{
	private readonly int tile, seed;
	private readonly int[] items;
	private readonly List<string> text;
	private const float S = .84f, L = 19.4f, Box = 40;
	private float Left => tile == TileID.DemonAltar || items.Length is > 0 and < 3 ? Math.Max(1, items.Length) * (Box + 4) + 6 : items.Length > 0 ? Box + 10 : 0;
	/// <param name="also">Another station already stands before it, this one has to be beside it.</param>
	public Bench(int tile, int makes, int seed, float w, bool also = false)
	{
		this.tile = tile;
		this.seed = seed;
		W = w;
		items = Stations.Items(tile).ToArray();
		text = Fit(FargoGuide.T(also ? "SrcBeside" : "Station", Stations.Name(tile)) + (makes > 1 ? " " + FargoGuide.T("Makes", makes) : ""), w - Left, S);
		H = Math.Max(Left > 0 ? Box : 0, text.Count * L) + 5;
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => items.Take(1);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		if (tile == TileID.DemonAltar)
			// both altars are three blocks wide and two high, the crimson one stands after the other on the sheet
			for (int i = 0; i < 6; i++)
				Book.Cell(tile, (WorldGen.crimson ? 54 : 0) + i % 3 * 18, i / 3 * 18, x + i % 3 * 13, y + 7 + i / 3 * 13, 13);
		else if (items.Length < 3)
			for (int i = 0; i < items.Length; i++)
				Book.Thing(items[i], x + i * (Box + 4), y, Box, Box);
		else
			Book.Thing(items, x, y, Box, Box);
		Text(text, x + Left, y + Math.Max(0, (Box - text.Count * L) / 2 - 1), S, L, Book.Ink);
	}
}

/// <summary>A whole recipe in one line of pictures: parts, an arrow, the station, and the conditions in words.</summary>
internal class Mix : Block
{
	private readonly List<(int[] t, int n)> parts;
	private readonly int[] at;
	private readonly int seed, per, makes;
	private readonly List<string> text;
	private const float Box = 38, S = .80f, L = 18;
	/// <param name="swap">An exchange: what comes out stands after the arrow, not the station.</param>
	public Mix(Recipe r, int seed, float w, bool swap = false)
	{
		this.seed = seed;
		parts = r.requiredItem.Select(q => (GuideData.Variants(r, q.type).Take(14).ToArray(), q.stack)).ToList();
		makes = r.createItem.stack;
		var tiles = r.requiredTile.Where(t => t >= 0).ToList();
		at = swap ? new[] { r.createItem.type } : tiles.SelectMany(Stations.Items).Take(14).ToArray();
		string place = tiles.Count == 0 ? FargoGuide.T("SrcByHand") : string.Join(", ", tiles.Select(Stations.Name)), when = When.Words(r.Conditions);
		text = Fit(string.Join(", ", new[] { place, when, makes > 1 ? "×" + makes : "" }.Where(q => q.Length > 0)), w, S);
		per = Math.Max(1, (int)((w - (at.Length > 0 ? Box + 26 : 0)) / (Box + 5)));
		W = Math.Min(w, Math.Max(Math.Min(parts.Count, per) * (Box + 5) + (at.Length > 0 ? Box + 26 : 0), text.Max(q => Book.Width(q, S)) + 2));
		H = (parts.Count + per - 1) / per * (Box + 5) + text.Count * L + 5;
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => parts.Where(q => q.t.Length == 1).Select(q => q.t[0]);
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < parts.Count; i++)
			Book.Thing(parts[i].t, x + i % per * (Box + 5), y + i / per * (Box + 5), Box, Box, parts[i].n);
		int row = (parts.Count + per - 1) / per;
		if (at.Length > 0)
		{
			float ax = x + Math.Min(parts.Count, per) * (Box + 5), ay = y + Box / 2;
			Book.Arrow(ax, ay, ax + 18, ay, seed % 2 == 0 ? .2f : -.2f, Book.Accent, 1.6f, seed);
			Book.Thing(at, ax + 24, y, Box, Box);
		}
		Text(text, x, y + row * (Box + 5) + 1, S, L, Book.Faded);
	}
}

/// <summary>The whole tree of a crafted thing: from the thing at the top down to what has to be found.</summary>
internal class CraftTree : Block
{
	private class Node { public int[] Any; public int Type, N, Depth; public List<Node> Kids = new(); public float X; public bool More; }
	private readonly Node root;
	private readonly List<Node> all = new();
	private readonly float size, step;
	private const float High = 68;
	public readonly int Levels, Leaves;
	/// <summary>One thing after another without branches: from what has to be found to the thing itself.</summary>
	public List<(int[] any, int n)> Line()
	{
		var l = new List<(int[], int)>();
		for (var n = root; n != null; n = n.Kids.FirstOrDefault())
			l.Insert(0, (n.Any, n.N));
		return l;
	}
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override IEnumerable<int> Things => all.Where(n => n.Any.Length == 1).Select(n => n.Type);

	/// <param name="recipe">Recipe of a thing that is made and not found, or null.</param>
	public CraftTree(int type, float w, Func<int, Recipe> recipe, int most = 11)
	{
		root = new Node { Type = type, Any = new[] { type }, N = 1 };
		var open = new Queue<Node>();
		open.Enqueue(root);
		int leaves = 1;
		// the upper levels first: a thing that finds no place for its parts keeps a mark that it has some
		while (open.Count > 0)
		{
			var n = open.Dequeue();
			all.Add(n);
			var r = n.Any.Length > 1 ? null : recipe(n.Type);
			if (r == null)
				continue;
			if (leaves + r.requiredItem.Count - 1 > most || n.Depth > 4)
			{
				n.More = true;
				continue;
			}
			leaves += r.requiredItem.Count - 1;
			int times = (n.N + r.createItem.stack - 1) / Math.Max(1, r.createItem.stack);
			foreach (var q in r.requiredItem)
			{
				var kid = new Node { Type = q.type, Any = GuideData.Variants(r, q.type).Take(14).ToArray(), N = q.stack * times, Depth = n.Depth + 1 };
				n.Kids.Add(kid);
				open.Enqueue(kid);
			}
		}
		Levels = all.Max(n => n.Depth);
		Leaves = leaves;
		step = Math.Min(62, w / leaves);
		size = Math.Min(42, step - 3);
		W = Math.Max(step * leaves, size + 8);
		float at = (W - step * leaves) / 2;
		void Seat(Node n)
		{
			foreach (var k in n.Kids)
				Seat(k);
			n.X = n.Kids.Count > 0 ? (n.Kids[0].X + n.Kids[^1].X) / 2 : at + step / 2;
			if (n.Kids.Count == 0)
				at += step;
		}
		Seat(root);
		H = Levels * High + 60;
	}
	public override bool Open => true;
	/// <summary>Only the things and the lines are taken, drawings may stand between the branches.</summary>
	public override void Occupy(Sheet s, float x, float y)
	{
		foreach (var n in all)
		{
			float top = y + (n == root ? 0 : 6 + n.Depth * High), box = n == root ? 50 : size;
			s.Mark(x + n.X - box / 2 - 4, top - 4, box + 8, box + 24);
			if (n.Kids.Count > 0)
				s.Mark(x + n.Kids[0].X - 4, y + (n.Depth + 1) * High - 10, n.Kids[^1].X - n.Kids[0].X + 8, 18);
		}
	}
	public override void Draw(float x, float y)
	{
		var ink = Color.Lerp(Book.Ink, Book.Accent, .4f) * .8f;
		foreach (var n in all)
		{
			float s = n == root ? 50 : size, cx = x + n.X, top = y + (n == root ? 0 : 6 + n.Depth * High);
			if (n.Kids.Count > 0)
			{
				float from = top + s + 2, bar = y + (n.Depth + 1) * High - 4, to = y + 4 + (n.Depth + 1) * High;
				Book.Line(new[] { new Vector2(cx, from), new Vector2(cx, bar) }, ink, 1.6f, n.Type, .5f);
				if (n.Kids.Count > 1)
					Book.Line(Enumerable.Range(0, 7).Select(i => new Vector2(MathHelper.Lerp(x + n.Kids[0].X, x + n.Kids[^1].X, i / 6f), bar)).ToList(), ink, 1.6f, n.Type + 1, .6f);
				foreach (var k in n.Kids)
					Book.Line(new[] { new Vector2(x + k.X, bar), new Vector2(x + k.X, to) }, ink, 1.6f, k.Type, .4f);
			}
			else if (n.More)
				for (int i = -1; i < 2; i++)
					Book.Line(new[] { new Vector2(cx + i * 3, top + s + (n.N > 1 ? 13 : 2)), new Vector2(cx + i * 8, top + s + (n.N > 1 ? 19 : 9)) }, ink * .8f, 1.3f, i, .2f);
			Book.Thing(n.Any, cx - s / 2, top, s, s);
			if (n.N < 2)
				continue;
			// the number stands under the thing, beside the branch that goes down from it
			string many = "×" + n.N;
			Book.Text(many, n.Kids.Count > 0 ? cx + 4 : cx - Book.Width(many, .80f) / 2, top + s - 3, .80f, n.Any.Sum(Book.Owned) >= n.N ? Book.Green : Book.Accent);
		}
	}
}

/// <summary>Ore, bar, helmet: things that turn into each other one after another.</summary>
internal class Chain : Block
{
	private readonly List<(int[] any, int n)> l;
	private const float Box = 42, Step = 70;
	public Chain(List<(int[], int)> l)
	{
		this.l = l;
		W = l.Count * Step - Step + Box + 6;
		H = Box + 20;
		Tilt = Lean(l.Count, .02f);
	}
	public override IEnumerable<int> Things => l.Where(q => q.any.Length == 1).Select(q => q.any[0]);
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float at = x + 3 + i * Step;
			Book.Thing(l[i].any, at, y, Box, Box);
			string many = "×" + l[i].n;
			if (l[i].n > 1)
				Book.Text(many, at + (Box - Book.Width(many, .80f)) / 2, y + Box - 1, .80f, l[i].any.Sum(Book.Owned) >= l[i].n ? Book.Green : Book.Accent);
			if (i > 0)
				Book.Arrow(at - Step + Box + 4, y + Box / 2, at - 4, y + Box / 2, i % 2 == 0 ? .2f : -.2f, Book.Accent, 1.7f, i);
		}
	}
}

/// <summary>A collection that is too large for one shelf: a click brings the next part of it.</summary>
internal class Cabinet : Block
{
	private static readonly Dictionary<string, int> at = new();
	private readonly List<int> l;
	private readonly string key;
	private readonly Scatter[] views;
	private readonly int per;
	private const float Size = 46, S = .84f;
	public Cabinet(string key, List<int> l, float w, int rows = 3)
	{
		this.key = key;
		this.l = l;
		W = w;
		int cols = Math.Max(1, (int)((w - 6 + 13) / (Size + 13))), need = (l.Count + cols - 1) / cols;
		// a few things more are another row, not another drawer
		if (need <= rows + 2)
			rows = need;
		per = cols * rows;
		views = new Scatter[(l.Count + per - 1) / per];
		Now();
		H = views[View].H + (views.Length > 1 ? 26 : 0);
		if (views.Length > 1)
			H = Math.Max(H, rows * (Size + 25) + 36);
		Tilt = Lean(l.Count, .006f);
	}
	private int View => at.GetValueOrDefault(key) % views.Length;
	private Scatter Now() => views[View] ??= new Scatter(l.Skip(View * per).Take(per).Select(t => (new[] { t }, (string)null)), Size, W);
	public override IEnumerable<int> Things => Now().Things;
	public override IEnumerable<string> Topics => Array.Empty<string>();
	public override void Draw(float x, float y)
	{
		var v = Now();
		v.Draw(x + (W - v.W) / 2, y);
		if (views.Length < 2)
			return;
		int left = l.Count - (View + 1) * per;
		string next = left > 0 ? FargoGuide.T("SrcNext", left) : FargoGuide.T("SrcFirst"), where = (View + 1) + " / " + views.Length;
		float nw = Book.Width(next, S), nx = x + W - nw - 8, ny = y + v.H + 6;
		bool on = Book.In(nx - 4, ny - 2, nw + 8, 24);
		Book.Text(where, x + 8, ny, S, Book.Faded);
		Book.Text(next, nx, ny, S, on ? Book.Red : Book.Accent);
		Book.Under(nx, ny + 19, nw, on ? Book.Red : Book.Accent * .7f, on ? 2 : 1.2f, l.Count);
		if (on && Book.Clicked())
			at[key] = (View + 1) % views.Length;
	}
}

/// <summary>What Shimmer does: a word, the things, and under them what has to happen first.</summary>
internal class Dip : Block
{
	private readonly int from, seed;
	private readonly List<(int[] t, int n)> to;
	private readonly List<string> word, note;
	private readonly int per;
	private const float Box = 46, S = .90f, L = 20.8f, NS = .80f, NL = 18.4f;
	private float Left => from > 0 ? Box + 48 : 0;
	/// <param name="from">The thing that is thrown in, 0 to show only the others.</param>
	public Dip(int from, string word, IEnumerable<(int[], int)> to, string note, int seed, float w)
	{
		this.from = from;
		this.seed = seed;
		this.to = to.ToList();
		this.word = Fit(word, w, S);
		this.note = Fit(note, w, NS);
		per = Math.Max(1, (int)((w - Left + 6) / (Box + 6)));
		W = Math.Min(w, Math.Max(Left + Math.Min(per, this.to.Count) * (Box + 6), this.word.Concat(this.note).Max(q => Book.Width(q, S))) + 2);
		H = this.word.Count * L + 3 + (this.to.Count + per - 1) / per * (Box + 6) + this.note.Count * NL + 3;
		Tilt = Lean(seed, .012f);
	}
	public override IEnumerable<int> Things => to.Where(q => q.t.Length == 1).Select(q => q.t[0]);
	/// <summary>The things stand in a row under the words.</summary>
	public override Vector2? Seat(int id) => null;
	public override void Draw(float x, float y)
	{
		Text(word, x, y, S, L, Book.Ink);
		float ty = y + word.Count * L + 3;
		if (from > 0)
		{
			Book.Thing(from, x, ty, Box, Box);
			// a drop falls, rings run over the water, something else comes out
			for (int i = 0; i < 3; i++)
				Book.Ring(x + Box + 21 - 6 - i * 5, ty + Box / 2 + 2 - i * 1.6f, 12 + i * 10, 5 + i * 3.4f, new Color(150, 96, 190) * (.85f - i * .2f), 1.4f, seed + i);
			Book.Line(new[] { new Vector2(x + Box + 21, ty + 8), new Vector2(x + Box + 21, ty + Box / 2) }, new Color(150, 96, 190) * .9f, 1.6f, seed, .4f);
		}
		for (int i = 0; i < to.Count; i++)
			Book.Thing(to[i].t, x + Left + i % per * (Box + 6), ty + i / per * (Box + 6), Box, Box, to[i].n);
		Text(note, x, ty + (to.Count + per - 1) / per * (Box + 6), NS, NL, Book.Faded);
	}
}
