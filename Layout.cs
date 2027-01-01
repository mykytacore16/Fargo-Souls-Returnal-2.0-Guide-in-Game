using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Sizes and outlines of the ink drawings, so that notes can be written right up to them.</summary>
internal static class Art
{
	internal class Shape { public float w, h, m = 999; public float[][] rows; }
	private static Dictionary<string, Shape> all;

	private static Dictionary<string, string[]> notes;
	internal class Stray { public int n; public string[] t; }
	/// <summary>o: drawings on the subject of the chapter, m: creatures of these places.</summary>
	internal class Theme { public string[] o; public Stray[] m; }
	private static Dictionary<string, Theme> themes;
	/// <summary>Simple drawings and creatures that belong to the chapter.</summary>
	public static Theme Of(string k) => themes.TryGetValue(k, out var t) ? t : themes["contents"];

	public static void Load(Mod mod)
	{
		all = JsonSerializer.Deserialize<Dictionary<string, Shape>>(mod.GetFileBytes("Assets/ink.json"), new JsonSerializerOptions { IncludeFields = true });
		notes = JsonSerializer.Deserialize<Dictionary<string, string[]>>(mod.GetFileBytes("Assets/notes.json"));
		themes = JsonSerializer.Deserialize<Dictionary<string, Theme>>(mod.GetFileBytes("Assets/theme.json"), new JsonSerializerOptions { IncludeFields = true });
		topics = JsonSerializer.Deserialize<Dictionary<string, string[]>>(mod.GetFileBytes("Assets/topics.json"));
		Real = JsonSerializer.Deserialize<Dictionary<string, string[]>>(mod.GetFileBytes("Assets/real.json"))
			.ToDictionary(q => q.Key, q => q.Value.Select(v => v.StartsWith("n:") ? -(int.TryParse(v[2..], out int n) ? n : ModContent.TryFind(v[2..], out ModNPC m) ? m.Type : 0) : GuideData.Item(v)).Where(v => v != 0).ToHashSet());
	}

	private static Dictionary<string, string[]> topics = new();
	public static IEnumerable<string> Topic(string k) => topics.TryGetValue(k, out var l) ? l : Array.Empty<string>();

	/// <summary>Drawings of real things and the items (or creatures, with a minus) they belong to.</summary>
	public static Dictionary<string, HashSet<int>> Real = new();

	/// <summary>Explanation under a drawing, if it needs one.</summary>
	public static string Note(string name) => notes != null && notes.TryGetValue(name, out var n) ? n[FargoGuide.Russian ? 0 : 1] : null;
	public static Shape Get(string name)
	{
		// a drawing made of strokes has no size of its own, only a shape
		if (Book.Inked(name) is { } d)
			return drawn.TryGetValue(name, out var q) ? q : drawn[name] = new Shape { w = 300 * d.A, h = 300 };
		return all != null && all.TryGetValue(name, out var s) && !name.StartsWith("Pen/d_") ? s : null;
	}
	private static readonly Dictionary<string, Shape> drawn = new();
	public static bool Has(string name) => Get(name) != null;

	public static Vector2 Fit(string name, float w, float h)
	{
		var s = Get(name);
		return s == null ? Vector2.Zero : new Vector2(s.w, s.h) * Math.Min(Math.Min(w / s.w, h / s.h), s.m * 1.4f / Math.Max(s.w, s.h));
	}
}

/// <summary>What is already written on a page. Everything new looks for a free place, as in a real notebook.</summary>
internal class Sheet
{
	private const int C = 4, GW = 109, GH = 121;
	private readonly bool[,] used = new bool[GW, GH];
	private Map map;
	private (float x, float y, float w, float h)? hole;
	/// <summary>What is free here right now.</summary>
	public Map Map() => map ??= new Map(used, C);

	private static int Lo(float v) => (int)MathF.Floor(v / C);
	private static int Hi(float v) => (int)MathF.Ceiling(v / C);

	public bool Free(float x, float y, float w, float h)
	{
		int x0 = Lo(x), y0 = Lo(y), x1 = Hi(x + w), y1 = Hi(y + h);
		if (x0 < 0 || y0 < 0 || x1 > GW || y1 > GH)
			return false;
		for (int j = y0; j < y1; j++)
			for (int i = x0; i < x1; i++)
				if (used[i, j])
					return false;
		return true;
	}

	public void Mark(float x, float y, float w, float h)
	{
		map = null;
		hole = null;
		for (int j = Math.Max(0, Lo(y)); j < Math.Min(GH, Hi(y + h)); j++)
			for (int i = Math.Max(0, Lo(x)); i < Math.Min(GW, Hi(x + w)); i++)
				used[i, j] = true;
	}

	private readonly List<(int x0, int y0, int x1, int y1)> kept = new();

	/// <summary>Keeps a place for drawings: nobody writes there. It is given back when the text of the page is ready.</summary>
	public bool Keep(float x, float y, float w, float h)
	{
		if (!Free(x, y, w, h))
			return false;
		Mark(x, y, w, h);
		kept.Add((Lo(x), Lo(y), Hi(x + w), Hi(y + h)));
		return true;
	}

	public void GiveBack()
	{
		map = null;
		hole = null;
		foreach (var (x0, y0, x1, y1) in kept)
			for (int j = y0; j < Math.Min(GH, y1); j++)
				for (int i = x0; i < Math.Min(GW, x1); i++)
					used[i, j] = false;
		kept.Clear();
	}

	/// <summary>Marks the outline of a drawing, not its box.</summary>
	public void Mark(string name, float x, float y, float w, float h, bool flip, float pad)
	{
		var s = Art.Get(name);
		if (s == null)
		{
			Mark(x, y, w, h);
			return;
		}
		float rh = h / s.rows.Length;
		for (int i = 0; i < s.rows.Length; i++)
		{
			float a = s.rows[i][0], b = s.rows[i][1];
			if (b <= a)
				continue;
			if (flip)
				(a, b) = (1 - b, 1 - a);
			Mark(x + a * w - pad, y + i * rh - pad * .5f, (b - a) * w + pad * 2, rh + pad);
		}
	}

	public void Clear()
	{
		map = null;
		hole = null;
		kept.Clear();
		Array.Clear(used);
	}

	/// <summary>Marks everything anew after blocks were moved. The places kept for drawings stay kept.</summary>
	public void Forget(IEnumerable<(Block b, float x, float y)> blocks)
	{
		map = null;
		hole = null;
		Array.Clear(used);
		foreach (var (x0, y0, x1, y1) in kept)
			for (int j = y0; j < Math.Min(GH, y1); j++)
				for (int i = x0; i < Math.Min(GW, x1); i++)
					used[i, j] = true;
		foreach (var (b, x, y) in blocks)
			if (b is not (Backdrop or Edge or Link or Flow))
				b.Occupy(this, x, y);
	}

	/// <summary>The largest empty rectangle of the page.</summary>
	public (float x, float y, float w, float h) Hole()
	{
		if (hole is { } known)
			return known;
		var up = new int[GW + 1];
		(int x, int y, int w, int h) best = default;
		float top = 0;
		var stack = new Stack<int>();
		for (int j = 0; j < GH; j++)
		{
			for (int i = 0; i < GW; i++)
				up[i] = used[i, j] ? 0 : up[i] + 1;
			stack.Clear();
			for (int i = 0; i <= GW; i++)
			{
				int cur = i < GW ? up[i] : 0;
				while (stack.Count > 0 && up[stack.Peek()] >= cur)
				{
					int h = up[stack.Pop()], from = stack.Count > 0 ? stack.Peek() + 1 : 0, w = i - from;
					// long narrow strips are worth less than a good square
					float value = Math.Min(w, h) * MathF.Sqrt(Math.Max(w, h));
					if (value > top)
						(top, best) = (value, (from, j - h + 1, w, h));
				}
				stack.Push(i);
			}
		}
		hole = (best.x * C, best.y * C, best.w * C, best.h * C);
		return hole.Value;
	}

	/// <summary>How much writing fits to the left and to the right of what is on the page.</summary>
	public int RoomySide()
	{
		int l = 0, r = 0;
		for (int j = 8; j < GH - 4; j++)
		{
			int a = 0, b = 0;
			while (a < GW && !used[a, j]) a++;
			while (b < GW && !used[GW - 1 - b, j]) b++;
			if (a >= 24) l += a;
			if (b >= 24) r += b;
		}
		return r >= l ? 1 : -1;
	}

	/// <summary>Widest free piece of the line, limited to the given range.</summary>
	/// <param name="side">0 the widest piece, 1 the one at the right edge, -1 the one at the left edge.</param>
	public (float x, float w) Gap(float y, float h, float from, float to, int side = 0)
	{
		int y0 = Math.Max(0, Lo(y)), y1 = Math.Min(GH, Hi(y + h)), bx = 0, bw = 0, start = -1;
		for (int i = Math.Max(0, Hi(from)); i <= Math.Min(GW, Lo(to)); i++)
		{
			bool ok = i < Math.Min(GW, Lo(to));
			for (int j = y0; ok && j < y1; j++)
				ok = !used[i, j];
			if (ok && start < 0)
				start = i;
			if (!ok && start >= 0)
			{
				int w = i - start;
				// a side means the piece that reaches that edge of the page, a line never jumps over the drawing
				if (side == 0 ? w > bw : side > 0 ? i >= Lo(to) - 3 : start <= Hi(from) + 3)
					(bx, bw) = (start, w);
				start = -1;
			}
		}
		return (bx * C, bw * C);
	}
}

/// <summary>Handwriting that goes around everything that is already on the page. Every line leans a little on its own.</summary>
internal class Flow : Block
{
	private readonly List<(string s, float x, float y, float tilt)> lines = new();
	private readonly float scale;
	private readonly Color? color;
	public bool Done;
	public string Rest = "";
	public float Bottom;

	public Flow(Sheet sheet, string text, float y, float scale, int seed, float from = 0, float to = Page.Width, Color? color = null, float maxW = 400, int side = 0)
	{
		this.scale = scale;
		this.color = color;
		var r = new Random(seed);
		float lead = 23.2f * scale;
		var words = text.Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
		int k = 0, skipped = 0;
		var busy = new List<(float x, float y, float w)>();
		while (k < words.Count && y + lead <= Page.Height)
		{
			var (gx, gw) = sheet.Gap(y, lead * .92f, from, to, side);
			gw = Math.Min(gw - 6, maxW);
			if (gw < 92)
			{
				y += 6;
				if (++skipped > 60)
					break;
				continue;
			}
			string line = "";
			while (k < words.Count && Book.Width(line.Length == 0 ? words[k] : line + " " + words[k], scale) <= gw)
				line = line.Length == 0 ? words[k++] : line + " " + words[k++];
			if (line.Length == 0)
			{
				y += 6;
				if (++skipped > 60)
					break;
				continue;
			}
			float w = Book.Width(line, scale), x = gx + 3 + (side > 0 ? 0 : Math.Min(gw - w, (float)r.NextDouble() * 7));
			lines.Add((line, x, y, ((float)r.NextDouble() - .5f) * .013f));
			busy.Add((x - 3, y, w + 6));
			y += lead + (float)r.NextDouble() * 1.4f;
		}
		// marked only now, otherwise the next line would stumble over the previous one
		foreach (var (bx, by, bw) in busy)
			sheet.Mark(bx, by, bw, lead * .92f);
		Done = k >= words.Count;
		Rest = string.Join(" ", words.Skip(k));
		Bottom = y;
		H = 0;
	}

	public override void Draw(float x, float y)
	{
		foreach (var (s, lx, ly, t) in lines)
		{
			Book.Th = t;
			Book.Pivot = new Vector2(x + lx, y + ly);
			Book.Text(s, x + lx, y + ly, scale, color ?? Book.Ink);
		}
		Book.Th = 0;
	}
}

/// <summary>Ink drawing on the page.</summary>
internal class Drawing : Block
{
	private readonly string name;
	private readonly bool flip;
	private readonly float blot, a;
	public bool Simple => a < 1;
	private readonly int seed;
	public Drawing(string name, float w, float h, bool flip, int seed, float blot = 0)
	{
		this.name = name;
		this.flip = flip;
		this.seed = seed;
		// simple drawings belong to the background
		a = name.Contains("/d_") ? .92f : 1;
		this.blot = a < 1 ? 0 : blot;
		W = w;
		H = h;
	}
	public override void Soon() => Book.SoftSoon(name);
	public override void Draw(float x, float y)
	{
		if (blot > 0)
			Book.Blot(x + W * .04f, y + H * .06f, W * .92f, H * .90f, seed, blot);
		Book.Soft(name, x, y, W, H, Color.White * a, flip ? Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally : 0);
	}
}

/// <summary>Heading written along the edge of the page, from the bottom up.</summary>
internal class Upright : Block
{
	private readonly Heading h;
	public Upright(string text, float scale, int seed, float max)
	{
		h = new Heading(text, scale, seed, max);
		W = h.H + 4;
		H = h.W;
	}
	public override void Draw(float x, float y)
	{
		Book.Pivot = new Vector2(x + W / 2, y + H / 2);
		Book.Th = -MathHelper.PiOver2 + h.Tilt * .5f;
		h.Draw(x + W / 2 - h.W / 2, y + H / 2 - h.H / 2);
	}
}

/// <summary>Traces of use: a cup ring, drops of ink, a scribbled out mistake.</summary>
internal class Trace : Block
{
	private readonly int kind, seed;
	public Trace(int kind, float size, int seed)
	{
		this.kind = kind;
		this.seed = seed;
		W = size;
		H = kind == 2 ? 15 : size;
		Tilt = Lean(seed, kind == 2 ? .10f : 3);
	}
	public override void Draw(float x, float y)
	{
		if (kind < 2)
		{
			Book.Img(Book.Tex(kind == 0 ? "Cup" : "Drops"), x, y, W, H, kind == 0 ? new Color(120, 82, 48) * .34f : new Color(34, 22, 24) * .85f);
			return;
		}
		Scribble(x, y, W, seed);
	}

	public static void Scribble(float x, float y, float w, int seed)
	{
		var p = new List<Vector2>();
		int n = (int)(w / 4.2f);
		for (int i = 0; i <= n; i++)
			p.Add(new Vector2(x + i * 4.2f + (i % 2) * 5, y + (i % 2 == 0 ? 1 : 12) + MathF.Sin(i * 1.7f + seed) * 2.2f));
		Book.Line(p, Book.Ink, 2.2f, seed);
		Book.Line(new[] { new Vector2(x - 2, y + 6), new Vector2(x + w + 5, y + 7) }, Book.Ink, 2.4f, seed + 1);
	}
}

/// <summary>Pale scenery under the writing. On every page it has another size and another place.</summary>
internal class Backdrop : Block
{
	private readonly string name;
	private readonly bool flip;
	private readonly float a;
	public Backdrop(string name, bool flip, float a, float size = 1) { this.name = name; this.flip = flip; this.a = a; (W, H) = ((Page.Width + 24) * size, (Page.Height + 10) * size); }
	public override void Occupy(Sheet s, float x, float y) { }
	public override void Draw(float x, float y)
	{
		// drawn once more on top of itself: a pale view must still be seen
		for (int i = 0; i < 2; i++)
			Book.Soft(name, x, y, W, H, Book.Haze * (i == 0 ? a : a * .4f), flip ? Microsoft.Xna.Framework.Graphics.SpriteEffects.FlipHorizontally : 0);
	}
	public override void Soon() => Book.SoftSoon(name);
}

/// <summary>Real golden chest above the loot.</summary>
internal class Chest : Block
{
	private static readonly Dictionary<int, int> bags = new();
	private readonly int type;
	public Chest(int npc, float w) { type = Of(npc); W = w; H = w * .84f; }
	public override IEnumerable<int> Things => System.Array.Empty<int>();

	/// <summary>The treasure bag of this boss in any difficulty. Who has none is known by his relic or his trophy.</summary>
	private static int Of(int npc)
	{
		if (bags.TryGetValue(npc, out int t))
			return t;
		try
		{
			var l = new List<Terraria.GameContent.ItemDropRules.DropRateInfo>();
			foreach (var r in Terraria.Main.ItemDropsDB.GetRulesForNPCID(npc, false))
				r.ReportDroprates(l, new Terraria.GameContent.ItemDropRules.DropRateInfoChainFeed(1));
			string Name(int i) => Terraria.ID.ItemID.Search.TryGetName(i, out string s) ? s : "";
			t = l.Select(d => d.itemId).FirstOrDefault(i => Terraria.ID.ItemID.Sets.BossBag[i]);
			foreach (string word in new[] { "Relic", "MasterTrophy", "Trophy" })
				if (t == 0)
					t = l.Select(d => d.itemId).FirstOrDefault(i => Name(i).EndsWith(word));
		}
		catch { }
		return bags[npc] = t;
	}
	public override void Draw(float x, float y)
	{
		Book.Blot(x - 8, y - 6, W + 16, H + 12, 3, .3f);
		if (type > 0)
		{
			Book.Thing(type, x, y, W, H, max: 4, tick: false);
			return;
		}
		Terraria.Main.instance.LoadItem(Terraria.ID.ItemID.GoldChest);
		Book.Pixels(Terraria.GameContent.TextureAssets.Item[Terraria.ID.ItemID.GoldChest].Value, null, x + W / 2, y + H / 2, W, H, 4);
	}
}

/// <summary>Real creature of the game with a word about it.</summary>
internal class Stray : Block
{
	private readonly int npc;
	private readonly bool flip;
	public Stray(int npc, float size, bool flip) { this.npc = npc; this.flip = flip; (W, H) = (Room(npc, size).X, Room(npc, size).Y); }
	/// <summary>Long creatures are shown whole, so they need a wide place.</summary>
	public static Vector2 Room(int npc, float size) => Book.Long(npc) == null ? new Vector2(size) : new Vector2(size * 2.6f, size * 2.6f / Book.LongAspect);
	public override void Draw(float x, float y) => Book.Mob(npc, x, y, W, H, max: 2.5f, flip: flip);
}

/// <summary>A few words next to a sketch, sometimes with a short arrow or in a cloud.</summary>
internal class Caption : Block
{
	private readonly List<string> l;
	private readonly int seed;
	private readonly float s;
	private readonly bool cloud;
	private readonly Vector2? to;
	public Caption(string text, float w, int seed, Vector2? to = null)
	{
		this.seed = seed;
		this.to = to;
		cloud = seed % 6 == 0;
		s = .80f + seed % 3 * .04f;
		l = Fit(text, w - (cloud ? 20 : 0), s);
		W = l.Max(q => Book.Width(q, s)) + (cloud ? 22 : 4);
		H = l.Count * 20.5f * s + (cloud ? 18 : 3);
		Tilt = Lean(seed, .07f);
	}
	public override void Draw(float x, float y)
	{
		float p = cloud ? 11 : 0;
		if (cloud)
		{
			var c = new List<Vector2>();
			int n = Math.Max(9, (int)((W + H) / 13));
			for (int i = 0; i <= n * 5; i++)
			{
				float a = i / (n * 5f) * MathHelper.TwoPi, k = 1 + .055f * MathF.Abs(MathF.Sin(a * n / 2)) - .02f;
				c.Add(new Vector2(x + W / 2 + MathF.Cos(a) * W * .54f * k, y + H / 2 + MathF.Sin(a) * H * .58f * k));
			}
			Book.Line(c, Book.Ink * .8f, 1.5f, seed);
		}
		for (int i = 0; i < l.Count; i++)
			Book.Text(l[i], x + p + (i * 7 + seed) % 5, y + p * .7f + i * 20.5f * s, s, Color.Lerp(Book.Ink, Book.Faded, .45f));
		if (to is { } t && !cloud)
		{
			var a = new Vector2(t.X > 0 ? x + W + 3 : x - 5, y + H * .5f);
			Book.Arrow(a.X, a.Y, a.X + t.X, a.Y + t.Y, seed % 2 == 0 ? .3f : -.3f, Book.Ink * .75f, 1.6f, seed);
		}
	}
}
