using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FargoGuide;

/// <summary>One piece of a handbook page: a heading, a text, a taped note, a thing with an explanation or a plan of a building.</summary>
internal class Lesson
{
	/// <summary>Heading of a new section, it stands above this piece.</summary>
	public string[] h;
	public string[] t, name;
	/// <summary>Things: any of them will do, they take turns.</summary>
	public List<string> it;
	public string plan;
	public Scheme scheme;
	/// <summary>Bosses and their money.</summary>
	public List<Purse> income;
	/// <summary>A townsperson instead of a thing.</summary>
	public System.Text.Json.JsonElement n;
	/// <summary>Name of a town and who lives there, with prices in percent.</summary>
	public string[] town;
	/// <summary>The pylon of this town.</summary>
	public string pylon;
	public List<Resident> who;
	public List<string[]> l;
	/// <summary>1: taped paper instead of plain writing.</summary>
	public int note;
	/// <summary>1: every thing is shown, they do not take turns.</summary>
	public int all;
	/// <summary>1: start from a clean page.</summary>
	public int page;
	public static string In(string[] s) => s == null ? "" : s[FargoGuide.Russian ? 0 : 1];
}

internal class Resident
{
	public System.Text.Json.JsonElement n;
	public int p;
	public static int Type(System.Text.Json.JsonElement e) => e.ValueKind == System.Text.Json.JsonValueKind.Number ? e.GetInt32() : e.ValueKind == System.Text.Json.JsonValueKind.String && Terraria.ModLoader.ModContent.TryFind(e.GetString(), out Terraria.ModLoader.ModNPC m) ? m.Type : 0;
}

/// <summary>Town of the plan: its biome, who lives there and what their prices are.</summary>
internal class Town : Block
{
	private readonly string name;
	private readonly List<(int npc, int p)> who;
	private readonly int seed;
	private const float Step = 62;
	private readonly int pylon;
	public Town(Lesson q, int seed)
	{
		this.seed = seed;
		name = Lesson.In(q.town);
		who = q.who.Select(r => (Resident.Type(r.n), r.p)).Where(r => r.Item1 > 0).ToList();
		pylon = GuideData.Item(q.pylon);
		W = Math.Max(who.Count * Step + 4, Book.Width(name, .98f) + 8 + (pylon > 0 ? 38 : 0));
		H = 112;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		Book.Text(name, x + 2, y, .98f, Book.Accent);
		Book.Under(x + 2, y + 22, Book.Width(name, .98f), Book.Accent, 1.6f, seed);
		if (pylon > 0)
			Book.Thing(pylon, x + Book.Width(name, .98f) + 10, y - 7, 32, 34, tick: false);
		// the ground they stand on
		Book.Line(new[] { new Vector2(x, y + 88), new Vector2(x + W, y + 87) }, Book.Ink, 1.8f, seed);
		for (int i = 0; i < who.Count; i++)
		{
			Book.Mob(who[i].npc, x + i * Step + 6, y + 30, 50, 57, max: 1.2f);
			string s = who[i].p + "%";
			Book.Text(s, x + i * Step + 31 - Book.Width(s, .84f) / 2, y + 92, .84f, Book.Green);
		}
	}
}

/// <summary>Thing, its name and why it is needed.</summary>
internal class Tool : Block
{
	private readonly int[] t;
	private readonly int seed, npc;
	private readonly bool right;
	private readonly List<string> name, text;
	private const float NS = .96f, TS = .86f;
	private readonly float box, lie, nl = NS * 22.5f, tl = TS * 23;
	public override IEnumerable<int> Things => t.Append(-npc);
	public Tool(Lesson q, int seed, float w)
	{
		this.seed = seed;
		W = w;
		t = q.it?.Select(GuideData.Item).Where(i => i > 0).ToArray() ?? Array.Empty<int>();
		npc = Resident.Type(q.n);
		right = seed % 3 == 1;
		box = 50 + seed % 4 * 4;
		lie = npc > 0 || t.Length == 0 ? box : Book.Wide(t[0], box, w > 230 ? 1.75f : 1.3f);
		string n = Lesson.In(q.name);
		if (n.Length == 0)
			n = string.Join(FargoGuide.T("OrJoin"), t.Take(2).Select(Lang.GetItemNameValue));
		name = Fit(n, W - lie - 10, NS);
		text = Fit(Lesson.In(q.t), W - lie - 10, TS);
		H = Math.Max(box + 6, name.Count * nl + 5 + text.Count * tl) + 5;
		Tilt = Lean(seed, .02f);
	}
	public override void Draw(float x, float y)
	{
		float ix = right ? x + W - lie : x, tx = right ? x : x + lie + 10;
		if (seed % 3 != 2)
			Book.Blot(ix - 6, y - 4, lie + 12, box + 10, seed, .32f);
		if (npc > 0)
			Book.Mob(npc, ix, y, box, box + 6, max: 1.5f);
		else
			Book.Thing(t, ix, y, lie, box, max: 2);
		Text(name, tx, y - 1, NS, nl, Book.Accent);
		Book.Under(tx, y + name.Count * nl, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.5f, seed);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], tx + (i * 5 + seed) % 4, y + name.Count * nl + 5 + i * tl, TS, Book.Ink);
	}
}

/// <summary>Several things that one piece of advice is about, all of them beside each other.</summary>
internal class Kit : Block
{
	private readonly int[] t;
	private readonly int seed, per;
	private readonly bool beside, right;
	private readonly List<string> name, text;
	private const float NS = .96f, TS = .86f;
	private readonly float box, side, nl = NS * 22.5f, tl = TS * 23;
	private int Rows => (t.Length + per - 1) / per;
	public override IEnumerable<int> Things => t;
	public Kit(Lesson q, int seed, float w)
	{
		this.seed = seed;
		W = w;
		t = q.it.Select(GuideData.Item).Where(i => i > 0).Distinct().ToArray();
		right = seed % 3 == 1;
		// a wide note has its pictures at the side, two by two, a narrow one above the words
		beside = w > 290;
		per = beside ? Math.Min(2, t.Length) : t.Length;
		box = beside ? 44 + seed % 3 * 3 : Math.Min(46 + seed % 3 * 3, (w - (t.Length - 1) * 5) / t.Length);
		side = beside ? per * (box + 5) + 6 : 0;
		name = Fit(Lesson.In(q.name) is { Length: > 0 } n ? n : string.Join(", ", t.Take(2).Select(Lang.GetItemNameValue)), W - side, NS);
		text = Fit(Lesson.In(q.t), W - side, TS);
		float words = name.Count * nl + 5 + text.Count * tl;
		H = (beside ? Math.Max(Rows * (box + 5), words) : box + 7 + words) + 5;
		Tilt = Lean(seed, .014f);
	}
	public override void Draw(float x, float y)
	{
		float ix = beside && right ? x + W - side + 6 : x, tx = beside && !right ? x + side : x, ty = beside ? y : y + box + 7;
		if (seed % 3 != 2)
			Book.Blot(ix - 5, y - 4, per * (box + 5) + 4, Rows * (box + 5) + 4, seed, .28f);
		for (int i = 0; i < t.Length; i++)
			Book.Thing(t[i], ix + i % per * (box + 5), y + i / per * (box + 5) + (beside ? 0 : (i * 7 + seed) % 5 - 2), box, box, max: 2.5f);
		Text(name, tx, ty - 1, NS, nl, Book.Accent);
		Book.Under(tx, ty + name.Count * nl, name.Max(q => Book.Width(q, NS)), Book.Accent, 1.5f, seed);
		for (int i = 0; i < text.Count; i++)
			Book.Text(text[i], tx + (i * 5 + seed) % 4, ty + name.Count * nl + 5 + i * tl, TS, Book.Ink);
	}
}

/// <summary>Plan of a building: real blocks and things of the game, sizes and notes in ink.</summary>
internal class Plan : Block
{
	private readonly string kind;
	private readonly List<string[]> l;
	/// <summary>Side of one block on the page: every pixel of the tile is a whole number of screen pixels.</summary>
	private float C => 16 * Book.Whole(kind == "house" ? 1.5f : 1);
	private float X, Y;

	public Plan(string kind, List<string[]> l, float w)
	{
		this.kind = kind;
		this.l = l ?? new();
		W = w;
		H = kind switch { "arena" => 300, "sky" => 330, "bridge" => 232, "house" => 262, "pond" => 232, "shaft" => 330, "farm" => 300, "garden" => 190, "hoik" => 210, _ => 200 };
	}

	private string L(int i) => i < l.Count ? Lesson.In(l[i]) : "";

	private void Row(int tile, int fx, int fy, float x, float y, int n)
	{
		for (int i = 0; i < n; i++)
			Book.Cell(tile, fx, fy, X + x + i * C, Y + y, C);
	}
	/// <summary>Row of wooden platforms.</summary>
	private void Deck(float x, float y, int n) => Row(TileID.Platforms, 0, 0, x, y, n);
	private void Fill(int tile, float x, float y, int n, int h)
	{
		for (int j = 0; j < h; j++)
			Row(tile, 18, 18, x, y + j * C, n);
	}
	private void Thing(int item, float x, float y, float s, bool sit = true, float max = 1.4f) => Book.Thing(item, X + x, Y + y, s, s, sit: sit, max: max);

	/// <summary>Size: a line with an arrow at both ends and the number beside it.</summary>
	private void Size(float x0, float y0, float x1, float y1, string s, float dx = 0, float dy = 0) => Book.Over(() => Measure(x0, y0, x1, y1, s, dx, dy));
	private void Measure(float x0, float y0, float x1, float y1, string s, float dx, float dy)
	{
		Vector2 a = new(X + x0, Y + y0), b = new(X + x1, Y + y1), m = (a + b) / 2;
		var c = Book.Red;
		Book.Arrow(m.X, m.Y, a.X, a.Y, 0, c, 1.6f, 1);
		Book.Arrow(m.X, m.Y, b.X, b.Y, 0, c, 1.6f, 2);
		float w = Book.Width(s, .86f);
		bool flat = Math.Abs(b.Y - a.Y) < 4;
		Book.Text(s, flat ? m.X - w / 2 + dx : m.X + 8 + dx, flat ? m.Y - 21 + dy : m.Y - 10 + dy, .86f, c);
	}

	/// <summary>A few words with an arrow to the place.</summary>
	private void Say(int i, float x, float y, float w, float tx, float ty, float bend = .25f) => Book.Over(() => Remark(i, x, y, w, tx, ty, bend));
	private void Remark(int i, float x, float y, float w, float tx, float ty, float bend)
	{
		string s = L(i);
		if (s.Length == 0)
			return;
		var t = Fit(s, w, .82f);
		for (int k = 0; k < t.Count; k++)
			Book.Text(t[k], X + x + k % 2 * 2, Y + y + k * 18.6f, .82f, Book.Ink);
		float tw = t.Max(q => Book.Width(q, .82f)), h = t.Count * 18.6f;
		// from the nearest side of the words
		var from = new Vector2(Math.Clamp(tx, x, x + tw), Math.Clamp(ty, y, y + h));
		if (from.X > x + 3 && from.X < x + tw - 3)
			from.Y = ty < y ? y - 2 : y + h + 1;
		else
			from.X += tx < x ? -4 : 4;
		Book.Arrow(X + from.X, Y + from.Y, X + tx, Y + ty, bend, Book.Accent, 1.7f, i + 3);
	}

	public override void Draw(float x, float y)
	{
		(X, Y) = (x, y);
		int n = (int)(W / C);
		switch (kind)
		{
			case "arena":
			{
				float[] rows = { 74, 146, 218 };
				foreach (float r in rows)
					Deck(0, r, n);
				Fill(TileID.Dirt, 0, 282, n, 1);
				for (int i = 0; i < 4; i++)
					Thing(ItemID.Torch, 30 + i * 118, 218 - 24, 24);
				Thing(ItemID.Campfire, 176, 218 - 32, 34);
				Thing(ItemID.HeartLantern, 154, 146 + C, 30, false);
				Thing(ItemID.StarinaBottle, 290, 146 + C, 28, false);
				Thing(ItemID.Sunflower, 372, 282 - 40, 40);
				Book.Hero(X + 214, Y + 146, 1.4f * .85f);
				Book.Symbol("eye", X + 392, Y + 30, 58);
				Size(4, 62, W - 6, 62, L(0));
				Size(66, 90, 66, 144, L(1));
				Say(2, 236, 250, 124, 198, 214, -.2f);
				Say(3, 54, 166, 92, 157, 176);
				Say(4, 322, 164, 100, 312, 172);
				Say(5, 6, 250, 150, 40, 226, -.2f);
				break;
			}
			case "sky":
			{
				for (int i = 0; i < 4; i++)
					Deck(i % 2 * C * 2, 70 + i * 68, n - 4);
				Thing(ItemID.Campfire, 190, 206 - 32, 34);
				Thing(ItemID.HeartLantern, 120, 206 + C, 30, false);
				Thing(ItemID.HoneyBucket, 300, 274 - 30, 28);
				Thing(ItemID.CatBast, 60, 206 - 36, 36);
				Book.Hero(X + 250, Y + 138, 1.4f * .85f);
				Book.Symbol("duke", X + 386, Y + 34, 62);
				Size(4, 52, W - 60, 52, L(0));
				Size(330, 86, 330, 136, L(1));
				Say(2, 262, 156, 150, 226, 190, -.2f);
				Say(3, 4, 88, 120, 78, 170);
				Say(4, 336, 226, 92, 326, 258);
				Say(5, 6, 292, 330, 60, 276, .2f);
				break;
			}
			case "bridge":
			{
				Deck(0, 110, n);
				Row(TileID.Ash, 18, 18, 0, 216, n);
				for (int i = 0; i < n; i++)
					Book.Img(Book.Tex("Pixel"), X + i * C, Y + 198 + 2 * MathF.Sin(i * 1.3f), C + 1, 18, new Color(224, 84, 34) * .75f);
				Book.Symbol("wof", X + 34, Y + 64, 72);
				Book.Hero(X + 264, Y + 110, 1.4f * .85f);
				Thing(ItemID.Campfire, 372, 110 - 32, 34);
				Thing(ItemID.HeartLantern, 300, 110 + C, 28, false);
				Book.Arrow(X + 286, Y + 90, X + 362, Y + 90, .12f, Book.Green, 2, 4);
				Size(4, 34, W - 6, 34, L(0));
				Say(1, 86, 44, 150, 70, 70);
				Say(2, 40, 136, 216, 120, 116, -.2f);
				Say(3, 340, 130, 92, 326, 126);
				break;
			}
			case "house":
			{
				// a room with a floor, a door, a table, a chair and a light: the smallest that a townsperson accepts
				int w = 11, h = 8;
				float ox = 84, oy = 36;
				for (int j = 0; j < h - 1; j++)
					for (int i = 1; i < w - 1; i++)
						Book.Cell(-WallID.Wood, 36, 36, X + ox + i * C, Y + oy + j * C, C);
				Fill(TileID.WoodBlock, ox, oy, w, 1);
				Fill(TileID.WoodBlock, ox, oy + (h - 1) * C, w, 1);
				Fill(TileID.WoodBlock, ox, oy + C, 1, h - 2);
				Fill(TileID.WoodBlock, ox + (w - 1) * C, oy + C, 1, h - 5);
				float fl = oy + (h - 1) * C;
				Thing(ItemID.WoodenDoor, ox + (w - 1) * C - 12, fl - 58, 58, max: 2);
				Thing(ItemID.WoodenTable, ox + 2.2f * C, fl - 46, 56, max: 2);
				Thing(ItemID.WoodenChair, ox + 5.2f * C, fl - 44, 36, max: 2);
				Thing(ItemID.Torch, ox + 1.4f * C, oy + 2 * C, 30, max: 2);
				Book.Mob(NPCID.Guide, X + ox + 7.4f * C, Y + fl - 66, 36, 66);
				Size(ox, oy - 12, ox + w * C, oy - 12, L(0));
				Size(ox - 14, oy, ox - 14, oy + h * C, L(1), -78, 34);
				Say(2, 318, 30, 114, ox + 2.8f * C, oy + 2.6f * C, -.12f);
				Say(3, 318, 104, 114, ox + (w - 1) * C + 16, fl - 30);
				Say(4, 74, 214, 330, ox + 5 * C, fl + 2, -.15f);
				break;
			}
			case "pond":
			{
				float top = 100;
				Fill(TileID.Dirt, 0, top, 4, 8);
				Fill(TileID.Dirt, (n - 4) * C, top, 4, 8);
				Fill(TileID.Dirt, 4 * C, top + 7 * C, n - 8, 1);
				Book.Img(Book.Tex("Pixel"), X + 4 * C, Y + top + 6, (n - 8) * C, 7 * C - 6, new Color(58, 122, 206) * .55f);
				Book.Hero(X + 30, Y + top, 1.4f * .85f);
				Thing(ItemID.WoodFishingPole, 38, top - 44, 34);
				Book.Line(new[] { new Vector2(X + 70, Y + top - 38), new Vector2(X + 128, Y + top - 20), new Vector2(X + 150, Y + top + 20) }, Book.Ink, 1.2f, 3);
				Thing(ItemID.Bass, 262, top + 30, 34, false);
				Thing(ItemID.SpecularFish, 316, top + 58, 30, false);
				Size(4 * C, top - 8, (n - 4) * C, top - 8, L(0));
				Size(9 * C + 40, top + 10, 9 * C + 40, top + 7 * C - 2, L(1));
				Say(2, 150, 0, 276, 290, top + 12, .12f);
				break;
			}
			case "shaft":
			{
				float sx = 92;
				int h = (int)(300 / C);
				Fill(TileID.Dirt, sx - 4 * C, 24, 4, h / 2);
				Fill(TileID.Stone, sx - 4 * C, 24 + h / 2 * C, 4, h - h / 2);
				Fill(TileID.Dirt, sx + 4 * C, 24, 4, h / 2);
				Fill(TileID.Stone, sx + 4 * C, 24 + h / 2 * C, 4, h - h / 2);
				for (int i = 0; i < 4; i++)
					Thing(ItemID.Torch, sx + 2, 50 + i * 74, 20);
				Book.Hero(X + sx + 2 * C + 2, Y + 176, 1.4f * .85f);
				Book.Arrow(X + sx + 2 * C + 22, Y + 150, X + sx + 2 * C + 22, Y + 236, .1f, Book.Accent, 2, 2);
				Size(sx, 14, sx + 4 * C, 14, L(0), 60, 12);
				Say(1, 214, 40, 214, sx + 8 * C + 4, 70);
				Say(2, 214, 128, 214, sx + 4 * C - 6, 150);
				Say(3, 214, 224, 214, sx + 8 * C + 4, 260);
				break;
			}
			case "hoik":
			{
				float fl = 128;
				Row(TileID.WoodBlock, 18, 18, 0, fl, n);
				Thing(ItemID.DD2ElderCrystal, 34, fl - 62, 60);
				Book.Ring(X + W - 74, Y + fl - 74, 58, 72, new Color(150, 60, 200), 2.4f, 3, 1.6f);
				Book.Ring(X + W - 62, Y + fl - 60, 34, 46, new Color(190, 110, 230), 2, 4, 1.4f);
				// three platforms cut into slopes at foot height
				for (int i = 0; i < 3; i++)
				{
					float px = 196 + i * C, py = fl - C;
					Book.Line(new[] { new Vector2(X + px, Y + py), new Vector2(X + px + C, Y + py), new Vector2(X + px, Y + py + C), new Vector2(X + px, Y + py) }, Book.Ink, 2, i, .2f);
				}
				Book.Mob(NPCID.DD2GoblinT1, X + 258, Y + fl - 46, 46, 46);
				Book.Arrow(X + 212, Y + fl - 44, X + 268, Y + fl - 62, -.3f, Book.Red, 2.2f, 2);
				Say(0, 150, fl + 26, 120, 212, fl + 2, -.2f);
				Say(1, 6, fl + 26, 90, 60, fl + 4, .2f);
				Say(2, W - 84, fl + 26, 84, W - 46, fl + 4, -.2f);
				Say(3, 118, 0, 210, 222, fl - C - 6, .15f);
				break;
			}
			case "farm":
			{
				float top = 52;
				Row(TileID.Stone, 18, 18, 0, top, n);
				Row(TileID.Stone, 18, 18, 0, top + 15 * C, n);
				Fill(TileID.Stone, 0, top + C, 1, 14);
				Fill(TileID.Stone, (n - 1) * C, top + C, 1, 14);
				float box = top + 9 * C;
				Row(TileID.Stone, 18, 18, 11 * C, box - C, 9);
				Row(TileID.Stone, 18, 18, 11 * C, box + 3 * C, 9);
				Book.Hero(X + 15.5f * C, Y + box + 3 * C, 1.4f * .85f);
				Thing(ItemID.SpikyBall, 4 * C, top + 15 * C - 24, 24);
				Thing(ItemID.SpikyBall, 7 * C, top + 15 * C - 24, 24);
				Thing(ItemID.SpikyBall, 25 * C, top + 15 * C - 24, 24);
				Book.Mob(NPCID.CaveBat, X + 5 * C, Y + top + 4 * C, 34, 30);
				Book.Mob(NPCID.Skeleton, X + 24 * C, Y + top + 15 * C - 44, 34, 44);
				Size(C, top - 8, (n - 1) * C, top - 8, L(0));
				Say(1, 190, top + 2 * C, 200, 15 * C, box - C - 2, .2f);
				Say(2, 34, top + 8.2f * C, 98, 5.6f * C, top + 15 * C - 26);
				Say(3, 284, top + 7.4f * C, 126, 25.6f * C, top + 15 * C - 46);
				break;
			}
		}
	}
}

internal static partial class Pages
{
	/// <summary>Pages of the handbook: how to prepare, not whom to fight.</summary>
	private static List<Page> Lessons(Chapter c)
	{
		New(0);
		var title = new Heading(c.Name, .74f, rng.Next(1000));
		Put(title, R(-4, 14), R(0, 5));
		sheet.Mark(0, 0, title.W + 10, title.H + 4);
		floor = title.H + 9;
		if (c.Hint.Length > 0)
			Write(c.Hint, .94f);
		var group = new List<(Func<float, Block> make, float[] widths)>();
		void Close()
		{
			while (group.Count > 0)
			{
				int i = group.FindIndex(q => Try(q.make, q.widths));
				if (i < 0)
					Place(group[i = 0].make, group[i].widths);
				group.RemoveAt(i);
			}
		}
		int number = -1;
		int first(int i)
		{
			while (i > 0 && c.page[i - 1].town != null)
				i--;
			return i;
		}
		foreach (var q in c.page)
		{
			int own = ++number;
			// towns of the plan stand two by two
			if (q.town != null)
			{
				if (own % 2 != first(own) % 2)
					continue;
				var pair = c.page.Skip(own).Take(2).Where(t => t.town != null).ToList();
				int from = note;
				note += 2;
				Close();
				Block Street(float w) => new Grid(pair.Select((t, i) => (Func<float, Block>)(_ => new Town(t, from + i))), w);
				Place(Street, 424f);
				continue;
			}
			bool drawn = q.plan != null || q.scheme != null || q.income != null;
			if (q.page == 1)
				New(0);
			// a new heading or a plan closes the group of notes before it
			if ((q.h != null || drawn) && group.Count > 0)
				Close();
			int seed = note++;
			Block Make(float w)
			{
				var b = Told(w);
				b.LessonNo = own;
				return b;
			}
			Block Told(float w) => q.scheme != null ? new Blueprint(q.scheme, q.l ?? new(), w, q.h != null ? 418 : 470) : q.income != null ? new Income(q.income, w) : q.plan != null ? new Plan(q.plan, q.l, w) : q.town != null ? new Town(q, seed) : q.all == 1 && q.it?.Count > 1 ? new Kit(q, seed, w) : q.it != null || q.n.ValueKind != System.Text.Json.JsonValueKind.Undefined ? new Tool(q, seed, w) : q.note == 1 ? new Note(Lesson.In(q.t), w) : new TextBlock(Lesson.In(q.t), .92f, Book.Ink, w);
			var widths = drawn ? new[] { 432f } : q.town != null ? new[] { 200f } : q.it != null || q.n.ValueKind != System.Text.Json.JsonValueKind.Undefined ? new[] { 204f, 214, 250, 300, 430 } : new[] { 206f, 250, 300, 360, 430 };
			if (q.h != null)
				HeadText(Lesson.In(q.h), Make, widths);
			else if (drawn)
				Place(Make, widths);
			// steps are read one after another
			else if (Lesson.In(q.name) is { } called && (called.StartsWith("Шаг ") || called.StartsWith("Step ")))
			{
				Close();
				floor = Math.Max(floor, last.Y);
				Place(Make, widths);
			}
			else
				group.Add((Make, widths));
		}
		Close();
		if (pages.Count % 2 == 1)
			New();
		Share(pages[^2], pages[^1]);
		return End();
	}

	private static void HeadText(string text, Func<float, Block> first, float[] widths) => Head("=" + text, false, first, widths);
}
