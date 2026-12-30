using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>A building in characters, one for every block: what the player copies.</summary>
internal class Scheme
{
	public class Piece { public string it; public int npc, flip; public float x, y, w = 1, h = 1; }
	public class Wire { public string c; public float[][] p; }
	public class Size { public float[] a, b; public string[] t; }

	public string[] rows;
	public Dictionary<string, string> key = new();
	public string back;
	public JsonElement room;
	public List<Piece> things = new(), mobs = new();
	public float[] hero;
	public List<Wire> wires = new();
	public List<Size> sizes = new();
	public float[][] marks = Array.Empty<float[]>();

	/// <summary>The same with left and right exchanged.</summary>
	public Scheme Mirror()
	{
		int n = rows[0].Length;
		float[] Turn(float[] p) => new[] { n - 1 - p[0], p[1] };
		Piece Over(Piece q) => new() { it = q.it, npc = q.npc, x = n - q.x - q.w, y = q.y, w = q.w, h = q.h, flip = 1 - q.flip };
		return new Scheme
		{
			rows = rows.Select(r => new string(r.Reverse().ToArray())).ToArray(), key = key, back = back,
			things = things.Select(Over).ToList(), mobs = mobs.Select(Over).ToList(), hero = hero == null ? null : new[] { n - 2 - hero[0], hero[1] },
			wires = wires.Select(q => new Wire { c = q.c, p = q.p.Select(Turn).ToArray() }).ToList(), sizes = sizes.Select(q => new Size { a = Turn(q.b), b = Turn(q.a), t = q.t }).ToList(), marks = marks.Select(Turn).ToArray()
		};
	}
}

/// <summary>Plan of a building from the real blocks of the game, with wires, sizes and numbers that are explained under it.</summary>
internal class Blueprint : Block
{
	private readonly Scheme s;
	private readonly List<List<string>> notes;
	private readonly (int tile, int wall, char liquid)[,] cell;
	private readonly int cols, rows;
	private readonly float plan, ox, oy;
	/// <summary>Side of a block: what was planned, in whole pixels of the screen for the present size of the book.</summary>
	private float c;
	private readonly List<(int n, float x, float y)> spots = new();
	private const float NS = .84f, NL = 18.6f;
	private readonly bool two;

	public override IEnumerable<int> Things => s.things.Select(t => GuideData.Item(t.it)).Where(t => t > 0).Distinct();
	// so many things stand here that no arrow should come to them from outside
	public override Vector2? Seat(int id) => null;

	/// <param name="most">Height that is free on the page.</param>
	public Blueprint(Scheme s, List<string[]> l, float w, float most = 470)
	{
		this.s = s;
		W = w;
		cols = s.rows[0].Length;
		rows = s.rows.Length;
		cell = new (int, int, char)[cols, rows];
		var rooms = Rooms();
		for (int j = 0; j < rows; j++)
			for (int i = 0; i < cols; i++)
			{
				var q = Read(s.rows[j][i] == '.' ? null : s.key.GetValueOrDefault(s.rows[j][i].ToString()));
				if (s.back != null && q.tile != 0 && rooms.Any(r => i >= r[0] && j >= r[1] && i <= r[2] && j <= r[3]) && (q.tile < 0 || !Solid(q.tile)))
					q.wall = q.wall > 0 ? q.wall : Read(s.back).wall;
				cell[i, j] = q;
			}
		// a block is a whole number of pixels of the screen, so no seams are seen between blocks
		float sixth = 16 * Book.Whole(1.5f), unit = 16 * Book.Whole(1);
		// room above and at the sides for the numbers of the sizes
		float Need(float lo, float hi) => s.sizes.Where(q => Math.Abs(q.a[0] - q.b[0]) < .5f && q.a[0] >= lo && q.a[0] <= hi).Select(q => Book.Width(Lesson.In(q.t), .80f) + 18).DefaultIfEmpty(0).Max();
		float left = Need(-1, .9f), right = Need(cols - 1.9f, cols + 1);
		// a size near the right side has its words behind it, they need paper too
		foreach (var q in s.sizes.Where(q => Math.Abs(q.a[0] - q.b[0]) < .5f && q.a[0] > .9f && q.a[0] < cols - 1.9f))
			right = Math.Max(right, Book.Width(Lesson.In(q.t), .80f) + 14 - (cols - q.a[0]) * 8);
		float room = w - left - right;
		c = cols * sixth <= room && rows * sixth < 250 ? sixth : Book.Snap(Math.Min(room / cols, Math.Min(330f / rows, unit)), true);
		oy = s.sizes.Any(q => q.a[1] < 1.5f && Math.Abs(q.a[1] - q.b[1]) < .5f) ? 20 : 2;
		notes = l.Select(q => Lesson.In(q)).Select(q => Fit(q, (w - 14) / 2 - 26, NS)).ToList();
		// a few short remarks stand under each other, more of them in two columns
		two = notes.Count > 2;
		if (!two)
			notes = l.Select(q => Fit(Lesson.In(q), w - 30, NS)).ToList();
		// a high building becomes smaller until its explanation fits on the same page
		while (true)
		{
			spots.Clear();
			float top = oy + rows * c + 12, a = top, b = top;
			for (int i = 0; i < notes.Count; i++)
			{
				float h = Math.Max(20, notes[i].Count * NL) + 5;
				if (two && b < a - 1)
				{
					spots.Add((i, (w + 14) / 2, b));
					b += h;
				}
				else
				{
					spots.Add((i, 0, a));
					a += h;
				}
			}
			H = Math.Max(a, b) + 2;
			if (H <= most || c < 6)
				break;
			c = Book.Snap(c - .6f, true);
		}
		ox = left + Math.Max(0, (room - cols * c) / 2);
		plan = c;
	}

	private List<int[]> Rooms()
	{
		if (s.room.ValueKind != JsonValueKind.Array)
			return s.back == null ? new() : new() { new[] { 0, 0, cols, rows } };
		var l = s.room.EnumerateArray().ToList();
		return l[0].ValueKind == JsonValueKind.Array ? l.Select(r => r.EnumerateArray().Select(v => v.GetInt32()).ToArray()).ToList() : new() { l.Select(v => v.GetInt32()).ToArray() };
	}

	private static (int tile, int wall, char liquid) Read(string k) => k switch
	{
		null => (-1, 0, ' '),
		"platform" => (TileID.Platforms, 0, ' '),
		"water" => (-1, 0, 'w'),
		"lava" => (-1, 0, 'l'),
		"honey" => (-1, 0, 'h'),
		_ when k.StartsWith("wall:") => (-1, int.Parse(k[5..]), ' '),
		_ => (int.Parse(k[5..]), 0, ' ')
	};
	private static bool Solid(int tile) => tile >= 0 && tile != TileID.Platforms;

	/// <summary>Picture of a block that fits its neighbours, as the game chooses it.</summary>
	private static Point Edge(bool u, bool d, bool l, bool r) => (u, d, l, r) switch
	{
		(true, true, true, true) => new(18, 18),
		(false, true, true, true) => new(18, 0),
		(true, false, true, true) => new(18, 36),
		(true, true, false, true) => new(0, 0),
		(true, true, true, false) => new(72, 0),
		(false, true, false, true) => new(0, 54),
		(false, true, true, false) => new(18, 54),
		(true, false, false, true) => new(0, 72),
		(true, false, true, false) => new(18, 72),
		(false, false, true, true) => new(108, 72),
		(true, true, false, false) => new(90, 0),
		(false, false, false, true) => new(162, 0),
		(false, false, true, false) => new(216, 0),
		(false, true, false, false) => new(108, 0),
		(true, false, false, false) => new(108, 54),
		_ => new(162, 54)
	};

	private static Color Liquid(char k) => k switch { 'w' => new Color(48, 110, 214), 'l' => new Color(236, 92, 24), _ => new Color(240, 176, 40) };
	private static Color Copper(string k) => k switch { "red" => new Color(210, 36, 36), "blue" => new Color(38, 86, 214), "green" => new Color(30, 150, 54), _ => new Color(214, 164, 10) };

	public override void Draw(float x, float y)
	{
		c = Book.Snap(plan + .05f, true);
		float X = Book.Snap(x + ox + cols * (plan - c) / 2), Y = Book.Snap(y + oy);
		bool Full(int i, int j) => i < 0 || j < 0 || i >= cols || j >= rows ? false : Solid(cell[i, j].tile);
		var pix = Book.Tex("Pixel");
		for (int j = 0; j < rows; j++)
			for (int i = 0; i < cols; i++)
			{
				var (t, wall, liquid) = cell[i, j];
				if (wall > 0)
					Book.Cell(-wall, 36, 36, X + i * c, Y + j * c, c);
				// one piece for the whole width: pieces side by side would show their seams
				if (liquid != ' ' && (i == 0 || cell[i - 1, j].liquid != liquid))
				{
					int n = 1;
					while (i + n < cols && cell[i + n, j].liquid == liquid)
						n++;
					bool open = j > 0 && cell[i, j - 1].liquid != liquid && !Full(i, j - 1);
					float cut = open ? Book.Snap(c * .2f) : 0;
					Book.Img(pix, X + i * c, Y + j * c + cut, n * c, c - cut, Liquid(liquid) * .62f);
				}
				if (t < 0)
					continue;
				var f = t == TileID.Platforms ? new Point(0, 0) : Edge(Full(i, j - 1), Full(i, j + 1), Full(i - 1, j), Full(i + 1, j));
				Book.Cell(t, f.X, f.Y, X + i * c, Y + j * c, c);
			}
		foreach (var q in s.things)
			if (GuideData.Item(q.it) is > 0 and var type)
			{
				float qx = X + q.x * c, qy = Y + q.y * c, qw = q.w * c, qh = q.h * c;
				if (!Book.Placed(type, qx, qy + qh, qw, c, q.flip == 1))
				{
					Book.Thing(type, qx, qy, qw, qh, tick: false, max: 3, sit: true);
					continue;
				}
				// a thing of the plan has a page like everything else
				if (!Book.In(qx, qy, qw, qh))
					continue;
				Book.Over(() => Book.Frame(qx - 2, qy - 2, qw + 4, qh + 4, Book.Red, 1.6f, type));
				Book.Lead(type, Lang.GetItemNameValue(type));
			}
		foreach (var q in s.mobs)
			Book.Mob(q.npc, X + q.x * c, Y + q.y * c, q.w * c, q.h * c, max: 2);
		if (s.hero != null)
			Book.Hero(X + (s.hero[0] + 1) * c, Y + (s.hero[1] + 1) * c, c / 16 * .92f);
		Book.Over(() => Notes(X, Y));
		for (int i = 0; i < spots.Count; i++)
		{
			var (n, nx, ny) = spots[i];
			Number(n, x + nx + 9, y + ny + 10);
			Text(notes[n], x + nx + 24, y + ny, NS, NL, Book.Ink);
		}
	}

	private static void Number(int n, float cx, float cy)
	{
		Book.Img(Book.Tex("Pixel"), cx - 8, cy - 8, 16, 16, new Color(255, 248, 226));
		Book.Frame(cx - 8.5f, cy - 8.5f, 17, 17, Book.Red, 1.4f, n + 2);
		string t = (n + 1).ToString();
		Book.Text(t, cx - Book.Width(t, .74f) / 2, cy - 9.5f, .74f, Book.Red);
	}

	/// <summary>Wires, sizes and numbers lie over the building.</summary>
	private void Notes(float X, float Y)
	{
		Vector2 At(float[] p) => new(X + (p[0] + .5f) * c, Y + (p[1] + .5f) * c);
		foreach (var q in s.wires)
		{
			var k = Copper(q.c);
			for (int i = 1; i < q.p.Length; i++)
			{
				Book.Line(new[] { At(q.p[i - 1]), At(q.p[i]) }, new Color(30, 16, 20) * .5f, 3.4f, i, .1f);
				Book.Line(new[] { At(q.p[i - 1]), At(q.p[i]) }, k, 2.1f, i, .1f);
			}
		}
		foreach (var q in s.sizes)
		{
			Vector2 a = At(q.a), b = At(q.b), m = (a + b) / 2;
			bool flat = Math.Abs(b.Y - a.Y) < Math.Abs(b.X - a.X);
			if (flat && q.a[1] < 1.5f)
				(a.Y, b.Y, m.Y) = (Y - 7, Y - 7, Y - 7);
			else if (!flat && q.a[0] < 1)
				(a.X, b.X, m.X) = (X - 8, X - 8, X - 8);
			else if (!flat && q.a[0] > cols - 2)
				(a.X, b.X, m.X) = (X + cols * c + 8, X + cols * c + 8, X + cols * c + 8);
			Book.Arrow(m.X, m.Y, a.X, a.Y, 0, Book.Red, 1.6f, 1);
			Book.Arrow(m.X, m.Y, b.X, b.Y, 0, Book.Red, 1.6f, 2);
			string t = Lesson.In(q.t);
			float w = Book.Width(t, .80f), tx = flat ? m.X - w / 2 : q.a[0] < 1 ? m.X - w - 7 : m.X + 7, ty = flat ? m.Y - 10 : m.Y - 10;
			// a number that stands here already keeps its place
			foreach (var k in s.marks.Select(At))
				if (k.X > tx - 14 && k.X < tx + w + 14 && k.Y > ty - 8 && k.Y < ty + 28)
				{
					if (flat)
						tx = k.X < m.X ? k.X + 15 : k.X - w - 15;
					else
						ty = k.Y < m.Y ? k.Y + 11 : k.Y - 30;
				}
			Book.Img(Book.Tex("Pixel"), tx - 4, ty + 1, w + 8, 18, new Color(255, 248, 226) * .94f);
			Book.Text(t, tx, ty, .80f, Book.Red);
		}
		for (int i = 0; i < s.marks.Length; i++)
			Number(i, At(s.marks[i]).X, At(s.marks[i]).Y);
	}
}

/// <summary>Farms of the handbook and the rare things they are good for.</summary>
internal class Farms
{
	public class Farm { public int lesson; public string[] name, stage; }
	public class Rarity { public string i, farm; public string[] better; public int Type; }
	public Dictionary<string, Farm> farms = new();
	public List<Rarity> rare = new();

	private static Farms all = new();
	private static Dictionary<int, Rarity> by = new();
	public static void Load(Mod mod)
	{
		all = mod.FileExists("Assets/farms.json") ? JsonSerializer.Deserialize<Farms>(mod.GetFileBytes("Assets/farms.json"), new JsonSerializerOptions { IncludeFields = true }) : new();
		by = new();
		foreach (var r in all.rare)
			if (GuideData.Item(r.i) is > 0 and var t && (string.IsNullOrEmpty(r.farm) || all.farms.ContainsKey(r.farm)))
				by[t] = r;
	}
	public static Rarity Of(int type) => by.GetValueOrDefault(type);
	public static Farm Named(string k) => k == null ? null : all.farms.GetValueOrDefault(k);
	public static int Chapter => GuideData.Chapters.FindIndex(c => c.k == "g_farm");
	/// <summary>The chance is so small that nobody should wait for it without a farm.</summary>
	public const float Little = .021f;
}

/// <summary>The chance is small: which farm to build for it, and what is quicker than a farm.</summary>
internal class FarmLink : Block
{
	private readonly Farms.Farm farm;
	private readonly int seed;
	private readonly bool alone;
	private readonly float top;
	private readonly List<string> name, note, better;
	private const float Box = 42, S = .94f, L = 21.8f, NS = .84f, NL = 19;
	public FarmLink(int type, int seed, float w)
	{
		this.seed = seed;
		var r = Farms.Of(type);
		farm = Farms.Named(string.IsNullOrEmpty(r?.farm) ? null : r.farm);
		// no farm brings this thing: only the quicker way is told
		alone = r != null && farm == null;
		float room = w - Box - 10;
		name = alone ? new() : Fit(farm != null ? Pages_Name(farm) : FargoGuide.T("FarmAny"), room, S);
		note = alone ? new() : Fit(farm?.stage != null ? Lesson.In(farm.stage) : FargoGuide.T("FarmAnyText"), room, NS);
		better = Fit(r?.better == null ? "" : alone ? Lesson.In(r.better) : FargoGuide.T("FarmBetter", Lesson.In(r.better)), w, NS);
		W = w;
		top = alone ? 0 : Math.Max(Box, name.Count * L + note.Count * NL + 3) + 5;
		H = top + better.Count * NL + 5;
		Tilt = Lean(seed, .012f);
	}
	private static string Pages_Name(Farms.Farm f) => Lesson.In(f.name);
	public override void Draw(float x, float y)
	{
		Text(better, x, y + top, NS, NL, Book.Green);
		if (alone)
			return;
		bool on = Book.In(x - 2, y - 2, W + 4, Math.Max(Box, name.Count * L + note.Count * NL));
		Book.Icon(Farms.Chapter, x + Box / 2, y + Box / 2, Box);
		var c = on ? Book.Red : Book.Accent;
		Text(name, x + Box + 10, y - 1, S, L, c);
		Book.Under(x + Box + 10, y + name.Count * L - 3, Book.Width(name[^1], S), c * (on ? 1 : .7f), on ? 1.9f : 1.2f, seed);
		Text(note, x + Box + 10, y + name.Count * L + 2, NS, NL, Book.Faded);
		if (on)
			Book.LeadTo(Farms.Chapter, name[0], farm?.lesson ?? 0);
	}
}
