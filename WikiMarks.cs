using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;

namespace FargoGuide;

// Blocks of the articles about the world. A thing, a creature and an effect are written as one number here, the same as the number of their page:
// an item is its own type, a creature its type with a minus, an effect the number of the buff added to Lore.Buffs.

/// <summary>One small picture with its tooltip and its link.</summary>
internal static class WorldMark
{
	public static void Draw(int id, float x, float y, float s, string note = null)
	{
		if (Lore.IsBuff(id))
		{
			int b = id - Lore.Buffs;
			bool on = Book.In(x, y, s, s);
			if (on)
				Book.Ring(x - 3, y - 3, s + 6, s + 6, Book.Red, 2, b);
			Book.Pixels(Measure.Ready(TextureAssets.Buff[b]), null, x + s / 2, y + s / 2, s * .92f, s * .92f);
			if (on)
				Book.Lead(id, Effects.Name(b) + (note != null ? "\n" + note : ""));
		}
		else if (id > 0)
			Book.Thing(id, x, y, s, s, 1, note);
		else if (id < 0)
			Book.Mob(-id, x, y, s, s, note);
	}
	/// <summary>Only things and creatures: the pages look for drawings of them.</summary>
	public static IEnumerable<int> Real(IEnumerable<int> l) => l.Where(i => i != 0 && i < Wild.Lands);
	public static string Name(int id) => Lore.IsBuff(id) ? Effects.Name(id - Lore.Buffs) : id > 0 ? Lang.GetItemNameValue(id) : Lang.GetNPCNameValue(-id);
}

/// <summary>Lines of a list: a word, dots, a value. A long value goes to the next line.</summary>
internal class WorldLedger : Block
{
	private readonly List<(string k, List<string> v, bool below)> l = new();
	private readonly int seed;
	private readonly Color? color;
	private const float S = .90f, L = 22;
	public WorldLedger(IEnumerable<(string k, string v)> rows, int seed, float w, Color? color = null)
	{
		this.seed = seed;
		this.color = color;
		// a row that only just misses makes the list a little wider, it does not fall apart
		var all = rows.ToList();
		if (all.Select(q => Book.Width(q.k, S) + Book.Width(q.v, S) + 19).Where(q => q < w + 40).DefaultIfEmpty(0).Max() is var need && need > w)
			w = need;
		W = w;
		foreach (var (k, v) in all)
		{
			bool below = Book.Width(k, S) + Book.Width(v, S) + 18 > w;
			l.Add((k, below ? Fit(v, w - 16, S) : new List<string> { v }, below));
		}
		H = l.Sum(q => (q.below ? 1 + q.v.Count : 1) * L) + 2;
	}
	public override void Draw(float x, float y)
	{
		foreach (var (k, v, below) in l)
		{
			Book.Text(k, x, y, S, Book.Ink);
			if (below)
			{
				Text(v, x + 16, y + L, S, L, color ?? Book.Accent);
				y += (1 + v.Count) * L;
				continue;
			}
			float vw = Book.Width(v[0], S);
			for (float q = x + Book.Width(k, S) + 6; q < x + W - vw - 6; q += 7)
				Book.Img(Book.Tex("Pixel"), q, y + 15.5f + MathF.Sin(q * .21f + seed) * .6f, 2.2f, 1.6f, Book.Faded * .55f);
			Book.Text(v[0], x + W - vw, y, S, color ?? Book.Accent);
			y += L;
		}
	}
}

/// <summary>WorldTable ruled by hand. The first column may have a picture before its words.</summary>
internal class WorldTable : Block
{
	private readonly List<(int id, List<string>[] cells, float h)> rows = new();
	private readonly List<string>[] head;
	private readonly float[] at, cw;
	private readonly float hh, pic;
	private readonly int seed, mark, line;
	private const float S = .84f, L = 19.4f, HS = .80f;
	/// <param name="shares">Width of every column as a part of the whole.</param>
	/// <param name="mark">Column that is written in red.</param>
	/// <param name="line">Row that is written in red, for example the difficulty of this world.</param>
	public WorldTable(string[] cols, float[] shares, IEnumerable<(int id, string[] cells)> all, int seed, float w, int mark = -1, int line = -1)
	{
		this.seed = seed;
		this.mark = mark;
		this.line = line;
		W = w;
		var list = all.ToList();
		pic = list.Any(q => q.id != 0) ? 34 : 0;
		float sum = shares.Sum(), x = 0;
		// the longest word of the first column never runs over the line beside it
		float own = Math.Max(shares[0] / sum * w, pic + 12 + list.SelectMany(q => q.cells[0].Split(' ')).Select(q => Book.Width(q, S)).DefaultIfEmpty(0).Max());
		at = new float[shares.Length];
		cw = new float[shares.Length];
		for (int i = 0; i < shares.Length; i++)
		{
			at[i] = x;
			cw[i] = i == 0 ? own : shares[i] / (sum - shares[0]) * (w - own);
			x += cw[i];
		}
		head = cols.Select((c, i) => Fit(c, cw[i] - (i == 0 ? 6 + pic : 6), HS)).ToArray();
		hh = head.Max(h => h.Count) * 18 + 8;
		foreach (var (id, cells) in list)
		{
			var c = cells.Select((q, i) => Fit(q, cw[i] - (i == 0 ? 6 + pic : 6), S)).ToArray();
			rows.Add((id, c, Math.Max(pic > 0 ? 34 : 0, c.Max(q => q.Count) * L + 5)));
		}
		H = hh + rows.Sum(r => r.h) + 4;
		Tilt = Lean(seed, .006f);
	}
	public override IEnumerable<int> Things => WorldMark.Real(rows.Select(r => r.id));
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < head.Length; i++)
			for (int n = 0; n < head[i].Count; n++)
				Book.Text(head[i][n], x + at[i] + (i == 0 ? pic : (cw[i] - Book.Width(head[i][n], HS)) / 2), y + n * 18 + (head.Max(h => h.Count) - head[i].Count) * 18, HS, i == mark ? Book.Red : Book.Accent);
		Book.Line(new[] { new Vector2(x, y + hh - 4), new Vector2(x + W * .5f, y + hh - 3), new Vector2(x + W, y + hh - 5) }, Book.Accent, 1.8f, seed);
		float ry = y + hh;
		for (int r = 0; r < rows.Count; r++)
		{
			var (id, cells, h) = rows[r];
			if (r % 2 == 1)
				Book.Img(Book.Tex("Pixel"), x - 2, ry - 1, W + 4, h - 1, Book.Paint * .16f);
			if (id != 0)
				WorldMark.Draw(id, x, ry + (h - 34) / 2, 30);
			for (int i = 0; i < cells.Length; i++)
				for (int n = 0; n < cells[i].Count; n++)
					Book.Text(cells[i][n], x + at[i] + (i == 0 ? pic : (cw[i] - Book.Width(cells[i][n], S)) / 2), ry + (h - 4 - cells[i].Count * L) / 2 + n * L, S, i == mark || r == line ? Book.Red : i == 0 ? Book.Ink : Color.Lerp(Book.Ink, Book.Accent, .4f));
			ry += h;
		}
		for (int i = 1; i < at.Length; i++)
			Book.Line(new[] { new Vector2(x + at[i] - 2, y + hh - 2), new Vector2(x + at[i] - 1, y + H - 4) }, Book.Ink * .22f, 1.1f, seed + i, .4f);
	}
}

/// <summary>Several rows of small pictures, each row with its own word before it: fish of one place, goods of one night.</summary>
internal class WorldLanes : Block
{
	private readonly List<(List<string> name, string place, List<(int id, string note)> things, float y, float h)> l = new();
	private readonly float left, size;
	private readonly int seed, per;
	private const float S = .88f, L = 20, Gap = 7;
	public WorldLanes(IEnumerable<(string name, List<(int id, string note)> things)> rows, int seed, float w, float size = 36, float left = 118)
	{
		this.seed = seed;
		this.size = size;
		this.left = left;
		W = w;
		per = Math.Max(1, (int)((w - left + Gap) / (size + Gap)));
		float y = 0;
		foreach (var (name, things) in rows)
		{
			// a place is known by its sign, the word beside it opens its page
			string place = Wild.Sign(name) != null ? name : null;
			var n = Fit(name, left - 8 - (place != null ? 26 : 0), S);
			float h = Math.Max(n.Count * L, (things.Count + per - 1) / per * (size + 4)) + 7;
			l.Add((n, place, things, y, h));
			y += h;
		}
		H = Math.Max(10, y - 4);
		Tilt = Lean(seed, .006f);
	}
	public override IEnumerable<int> Things => WorldMark.Real(l.SelectMany(q => q.things.Select(t => t.id)));
	public override void Draw(float x, float y)
	{
		for (int r = 0; r < l.Count; r++)
		{
			var (name, place, things, ry, h) = l[r];
			float ty = y + ry + (Math.Min(h - 7, size + 4) - name.Count * L) / 2, tx = x;
			int page = place != null ? Wild.Page(place) : 0;
			bool on = page != 0 && Book.In(x, y + ry, left - 6, h - 6);
			if (place != null && Wild.Sign(place) is { } sign)
			{
				Book.Sign(sign, x + 11, y + ry + Math.Min(h - 7, size + 4) / 2, 22);
				tx += 26;
			}
			Text(name, tx, Math.Max(y + ry, ty), S, L, on ? Book.Red : Book.Accent);
			if (on)
				Book.Lead(page, place);
			// lines of the same length, never one lonely thing on the last of them
			int lines = Math.Max(1, (things.Count + per - 1) / per), row = Math.Max(1, (things.Count + lines - 1) / lines);
			for (int i = 0; i < things.Count; i++)
				WorldMark.Draw(things[i].id, x + left + i % row * (size + Gap), y + ry + i / row * (size + 4), size, things[i].note);
			if (r < l.Count - 1)
				Book.Line(new[] { new Vector2(x, y + ry + h - 4), new Vector2(x + W * .55f, y + ry + h - 3.4f), new Vector2(x + W, y + ry + h - 4.4f) }, Book.Ink * .22f, 1.1f, seed + r, .5f);
		}
	}
}

/// <summary>What turns into what: things with arrows between them, a long row goes on in the next line.</summary>
internal class WorldChains : Block
{
	private readonly List<(int id, float x, float y)> things = new();
	private readonly List<(float x, float y, bool both, bool down)> arrows = new();
	private readonly float size;
	private readonly int seed;
	private const float Arrow = 26, Row = 10;
	/// <param name="l">Every row: the things in order and whether the last one turns into the first one again.</param>
	public WorldChains(IEnumerable<(List<int> ids, bool ring)> l, int seed, float w, float size = 40)
	{
		this.size = size;
		this.seed = seed;
		W = w;
		float x = 0, y = 0;
		foreach (var (ids, ring) in l)
		{
			bool pair = ids.Count == 2;
			float need = ids.Count * size + (ids.Count - 1) * Arrow;
			// a short row never breaks in the middle
			if (x > 0 && x + need > w)
			{
				x = 0;
				y += size + Row;
			}
			for (int i = 0; i < ids.Count; i++)
			{
				if (i > 0)
				{
					if (x + Arrow + size > w + 1)
					{
						arrows.Add((x + 3, y + size / 2, false, true));
						x = 0;
						y += size + Row;
					}
					else
					{
						arrows.Add((x + 3, y + size / 2, pair && ring, false));
						x += Arrow;
					}
				}
				things.Add((ids[i], x, y));
				x += size;
			}
			if (ring && !pair && x + Arrow + size * .6f < w)
			{
				arrows.Add((x + 3, y + size / 2, false, false));
				things.Add((ids[0], x + Arrow, y));
				x += Arrow + size;
			}
			x += 26;
		}
		H = y + size + 6;
		Tilt = Lean(seed, .008f);
	}
	public override IEnumerable<int> Things => WorldMark.Real(things.Select(q => q.id));
	public override void Draw(float x, float y)
	{
		foreach (var (ax, ay, both, down) in arrows)
		{
			if (down)
				Book.Text("→", x + ax, y + ay - 12, .9f, Book.Accent);
			else
			{
				Book.Arrow(x + ax + (both ? 10 : 0), y + ay, x + ax + 20, y + ay, 0, Book.Accent, 1.8f, seed + (int)ax);
				if (both)
					Book.Arrow(x + ax + 10, y + ay, x + ax, y + ay, 0, Book.Accent, 1.8f, seed + (int)ax + 1);
			}
		}
		foreach (var (id, tx, ty) in things)
			WorldMark.Draw(id, x + tx, y + ty, size);
	}
}

/// <summary>Many effects side by side, the name is shown under the mouse.</summary>
internal class WorldIcons : Block
{
	private readonly List<int> l;
	private readonly int per, seed;
	private readonly float Box = 36, Step = 45;
	public WorldIcons(List<int> l, int seed, float w)
	{
		this.l = l;
		this.seed = seed;
		// a very large group gets smaller pictures, it still has to fit on one page
		if (l.Count > 60)
			(Box, Step) = (30, 38);
		int most = Math.Max(1, (int)((w + Step - Box) / Step)), rows = (l.Count + most - 1) / most;
		per = Math.Min(most, (l.Count + rows - 1) / rows);
		W = per * Step - (Step - Box);
		H = rows * Step - (Step - Box) + 5;
		Tilt = Lean(seed, .008f);
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float ix = x + i % per * Step, iy = y + i / per * Step;
			Book.Frame(ix - 2, iy - 2, Box + 4, Box + 4, Book.Ink * .28f, 1.1f, seed + i);
			WorldMark.Draw(l[i], ix, iy, Box);
		}
	}
}

/// <summary>A thing, a creature or an effect with its name and a word about it. The name opens its page.</summary>
internal class WorldEntry : Block
{
	private readonly int id, seed;
	private readonly List<string> name, note;
	private readonly float box;
	private const float NS = .82f, NL = 18.8f;
	private readonly float s, l;
	public override IEnumerable<int> Things => WorldMark.Real(new[] { id });
	public WorldEntry(int id, string note, int seed, float w, float box = 42, float s = .92f)
	{
		this.id = id;
		this.seed = seed;
		this.box = box;
		this.s = s;
		l = s * 22.8f;
		name = Fit(WorldMark.Name(id), w - box - 10, s);
		this.note = Fit(note, w - box - 10, NS);
		W = Math.Min(w, box + 10 + Math.Max(name.Max(q => Book.Width(q, s)), this.note.Count == 0 ? 0 : this.note.Max(q => Book.Width(q, NS))) + 3);
		H = Math.Max(box, name.Count * l + 2 + this.note.Count * NL) + 5;
		Tilt = Lean(seed, .016f);
	}
	public override void Draw(float x, float y)
	{
		bool on = Book.In(x + box + 6, y - 2, W - box - 4, name.Count * l + 2);
		WorldMark.Draw(id, x, y, box);
		var c = on ? Book.Red : Book.Accent;
		Text(name, x + box + 10, y, s, l, c);
		Book.Under(x + box + 10, y + name.Count * l - 2, Book.Width(name[^1], s), c * (on ? 1 : .6f), on ? 1.9f : 1.1f, seed);
		Text(note, x + box + 10, y + name.Count * l + 2, NS, NL, Book.Ink);
		if (!on)
			return;
		if (id < 0 && Progress.ChapterOf(-id) is { } boss)
			Book.LeadTo(GuideData.Chapters.FindIndex(q => q.k == boss), GuideData.Chapters.Find(q => q.k == boss).Name);
		else
			Book.Lead(id);
	}
}

/// <summary>Scrap of red bordered paper: what kills here in Eternity Mode and what saves from it.</summary>
internal class WorldDanger : Block
{
	private readonly List<List<string>> l;
	private readonly List<int> save;
	private readonly List<string> with;
	private readonly string head;
	private readonly int seed;
	private const float S = .88f, L = 20.4f, Pad = 18, Box = 38;
	private static readonly Color warn = new(166, 34, 40);
	public WorldDanger(string head, IEnumerable<string> all, List<int> save, int seed, float w)
	{
		this.head = head;
		this.save = save;
		this.seed = seed;
		W = w;
		l = all.Select(t => Fit(t, w - Pad * 2 - 16, S)).ToList();
		with = save.Count > 0 ? Fit(FargoGuide.T("LoreSaves"), w - Pad * 2, S) : new();
		int per = Math.Max(1, (int)((w - Pad * 2) / (Box + 8)));
		H = 44 + l.Sum(q => q.Count * L + 5) + (save.Count > 0 ? with.Count * L + (save.Count + per - 1) / per * (Box + 6) + 4 : 0) + 14;
		Tilt = Lean(seed, .022f);
	}
	public override IEnumerable<int> Things => save;
	public override void Draw(float x, float y)
	{
		Book.Img(Book.Tex("Pixel"), x + 5, y + 7, W - 4, H - 6, new Color(70, 40, 30) * .16f);
		Book.Img(Book.Tex("Note"), x, y + 2, W, H - 4, new Color(255, 226, 214));
		Book.Frame(x + 7, y + 9, W - 14, H - 18, warn * .9f, 2, seed);
		// a mark that is seen from afar
		Book.Line(new[] { new Vector2(x + Pad + 9, y + 17), new Vector2(x + Pad + 19, y + 35), new Vector2(x + Pad - 1, y + 35), new Vector2(x + Pad + 9, y + 17) }, warn, 2.2f, seed, .4f);
		Book.Text("!", x + Pad + 6, y + 18, .8f, warn);
		Book.Text(head, x + Pad + 28, y + 16, Math.Min(1f, (W - Pad * 2 - 30) / Math.Max(1, Book.Width(head, 1))), warn);
		float ty = y + 42;
		foreach (var t in l)
		{
			Book.Ring(x + Pad + 1, ty + 7, 5, 5, warn, 2, seed);
			Text(t, x + Pad + 14, ty, S, L, Book.Ink);
			ty += t.Count * L + 5;
		}
		if (save.Count == 0)
			return;
		Text(with, x + Pad, ty, S, L, Book.Green);
		ty += with.Count * L + 2;
		int per = Math.Max(1, (int)((W - Pad * 2) / (Box + 8)));
		for (int i = 0; i < save.Count; i++)
			WorldMark.Draw(save[i], x + Pad + i % per * (Box + 8), ty + i / per * (Box + 6), Box);
	}
}

/// <summary>WorldBosses side by side, each opens its chapter.</summary>
internal class WorldBosses : Block
{
	private readonly List<int> l;
	private readonly int per;
	private const float Box = 40, Step = 48;
	public WorldBosses(List<int> l, float w)
	{
		this.l = l;
		per = Math.Clamp((int)((w + Step - Box) / Step), 1, l.Count);
		W = per * Step - (Step - Box);
		H = (l.Count + per - 1) / per * Step - 4;
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float bx = x + i % per * Step, by = y + i / per * Step;
			bool on = Book.In(bx, by, Box, Box);
			if (on)
				Book.Ring(bx - 3, by - 3, Box + 6, Box + 6, Book.Red, 2, i);
			Book.Icon(l[i], bx + Box / 2, by + Box / 2, Box);
			if (on)
				Book.LeadTo(l[i], GuideData.Chapters[l[i]].Name);
		}
	}
}

/// <summary>A picture and a few words about it, without a title.</summary>
internal class WorldFact : Block
{
	private readonly int id, seed;
	private readonly List<string> text;
	private const float S = .86f, L = 19.8f, Box = 40;
	public override IEnumerable<int> Things => WorldMark.Real(new[] { id });
	public WorldFact(int id, string t, int seed, float w)
	{
		this.id = id;
		this.seed = seed;
		W = w;
		text = Fit(t, w - Box - 9, S);
		H = Math.Max(Box, text.Count * L) + 5;
		Tilt = Lean(seed, .012f);
	}
	public override void Draw(float x, float y)
	{
		WorldMark.Draw(id, x, y + (H - 5 > Box + 24 ? 4 : (H - 5 - Box) / 2), Box);
		Text(text, x + Box + 9, y + (H - 5 - text.Count * L) / 2, S, L, Book.Ink);
	}
}

/// <summary>What two things make together: a + b = c.</summary>
internal class WorldMix : Block
{
	private readonly List<(int a, int b, int c, List<string> t)> l;
	private readonly int seed;
	private const float Box = 40, Left = Box * 3 + 56, S = .86f, L = 19.8f;
	public WorldMix(IEnumerable<(int a, int b, int c, string t)> all, int seed, float w)
	{
		this.seed = seed;
		W = w;
		l = all.Select(q => (q.a, q.b, q.c, Fit(q.t, w - Left - 6, S))).ToList();
		H = l.Sum(High);
		Tilt = Lean(seed, .008f);
	}
	private static float High((int a, int b, int c, List<string> t) q) => Math.Max(Box, q.t.Count * L) + 9;
	public override IEnumerable<int> Things => WorldMark.Real(l.SelectMany(q => new[] { q.a, q.b, q.c }));
	public override void Draw(float x, float y)
	{
		foreach (var q in l)
		{
			float h = High(q) - 9, cy = y + (h - Box) / 2;
			WorldMark.Draw(q.a, x, cy, Box);
			Book.Text("+", x + Box + 5, cy + 8, 1f, Book.Accent);
			WorldMark.Draw(q.b, x + Box + 22, cy, Box);
			Book.Arrow(x + Box * 2 + 26, cy + Box / 2, x + Box * 2 + 48, cy + Box / 2, .1f, Book.Accent, 1.9f, seed);
			WorldMark.Draw(q.c, x + Box * 2 + 52, cy, Box);
			Text(q.t, x + Left + 6, y + (h - q.t.Count * L) / 2, S, L, Book.Ink);
			y += h + 9;
		}
	}
}

/// <summary>A place worth finding: a view of it or a thing that stands for it, its name, what to do there and what lies there.</summary>
internal class WorldSite : Block
{
	private readonly string place;
	private readonly int id, seed, per;
	private readonly List<string> name, text;
	private readonly List<int> things;
	private readonly float pic, ph;
	private const float NS = .98f, NL = 22.4f, S = .84f, L = 19.4f, Box = 34;
	public WorldSite(string name, string place, int id, string text, List<int> things, int seed, float w)
	{
		this.place = Wild.View(place) != null ? place : null;
		this.id = id;
		this.seed = seed;
		this.things = things;
		W = w;
		pic = this.place != null ? Math.Min(128, w * .36f) : 58;
		ph = this.place != null ? pic * .62f : 58;
		this.name = Fit(name, w - pic - 12, NS);
		this.text = Fit(text, w - pic - 12, S);
		per = Math.Max(1, (int)((w - pic - 12) / (Box + 6)));
		H = Math.Max(ph + 8, this.name.Count * NL + 4 + this.text.Count * L + (things.Count > 0 ? (things.Count + per - 1) / per * (Box + 4) + 4 : 0)) + 6;
		Tilt = Lean(seed, .010f);
	}
	public override IEnumerable<int> Things => WorldMark.Real(things.Append(id));
	public override void Draw(float x, float y)
	{
		if (place != null && Wild.View(place) is { } v)
		{
			var pix = Book.Tex("Pixel");
			Book.Img(pix, x + 2, y + 5, pic, ph, Book.Ink * .20f);
			Book.Img(pix, x, y + 2, pic, ph, new Color(252, 247, 234));
			Book.Fill(v.t, x + 4, y + 6, pic - 8, ph - 8, v.c.R + v.c.G + v.c.B < 240 ? Color.Lerp(v.c, Color.White, .38f) : v.c);
			if (Wild.Glow(v.t) is > 0 and var glow)
				Book.Fill(v.t, x + 4, y + 6, pic - 8, ph - 8, new Color(glow, glow, glow, 0f));
			Book.Frame(x, y + 2, pic, ph, Book.Ink * .75f, 1.3f, seed);
			if (id != 0)
				WorldMark.Draw(id, x + pic - 42, y + ph - 40, 38);
			if (Wild.Page(place) is > 0 and var page && Book.In(x, y + 2, pic, ph) && Book.Hover == 0)
				Book.Lead(page, place);
		}
		else
		{
			Book.Blot(x - 4, y - 2, pic + 6, ph + 6, seed, .34f);
			WorldMark.Draw(id, x + 3, y + 3, pic - 8);
		}
		float tx = x + pic + 12;
		Text(name, tx, y, NS, NL, Book.Accent);
		Book.Under(tx, y + name.Count * NL - 1, Book.Width(name[^1], NS), Book.Accent * .8f, 1.5f, seed);
		Text(text, tx, y + name.Count * NL + 4, S, L, Book.Ink);
		float ty = y + name.Count * NL + 7 + text.Count * L;
		for (int i = 0; i < things.Count; i++)
			WorldMark.Draw(things[i], tx + i % per * (Box + 6), ty + i / per * (Box + 4), Box);
	}
}

/// <summary>Eight nights of the moon: how it looks, what it does to fishing and what is sold only then.</summary>
internal class WorldMoon : Block
{
	private readonly List<(string name, string note, List<(int id, string note)> goods)> l;
	private readonly int from, seed, now, per;
	private readonly List<List<string>> words;
	private const float Box = 46, Left = 200, Thing = 32, S = .90f, NS = .80f;
	/// <param name="from">Phase of the first row.</param>
	public WorldMoon(List<(string name, string note, List<(int id, string note)> goods)> l, int from, int now, int seed, float w)
	{
		this.l = l;
		this.from = from;
		this.now = now - from;
		this.seed = seed;
		W = w;
		per = Math.Max(1, (int)((w - Left) / (Thing + 6)));
		words = l.Select(q => Fit(q.note, Left - Box - 18, NS)).ToList();
		H = l.Select((_, i) => High(i)).Sum();
	}
	private float High(int i) => Math.Max(Box + 4, Math.Max((l[i].goods.Count + per - 1) / per * (Thing + 4), 21 + words[i].Count * 18)) + 6;
	public override void Draw(float x, float y)
	{
		var t = TextureAssets.Moon[Math.Clamp(Main.moonType, 0, TextureAssets.Moon.Length - 1)];
		var moon = Measure.Ready(t);
		for (int i = 0; i < l.Count; i++)
		{
			float h = High(i);
			if (i == now)
				Book.Blot(x - 8, y - 6, Left + 6, h + 6, seed, .50f);
			// the night sky behind it, a pale moon would be lost on paper
			Book.Img(Book.Tex("Blot0"), x - 6, y - 5, Box + 12, Box + 10, new Color(22, 26, 58) * .92f);
			Book.Pixels(moon, moon.Frame(1, 8, 0, from + i), x + Box / 2, y + Box / 2, Box * .84f, Box * .84f, 1, null, false);
			Book.Text(l[i].name, x + Box + 12, y + 1, Math.Min(S, S * (Left - Box - 16) / Math.Max(1, Book.Width(l[i].name, S))), i == now ? Book.Red : Book.Accent);
			Text(words[i], x + Box + 12, y + 22, NS, 18, Book.Ink);
			for (int n = 0; n < l[i].goods.Count; n++)
				WorldMark.Draw(l[i].goods[n].id, x + Left + n % per * (Thing + 6), y + n / per * (Thing + 4), Thing, l[i].goods[n].note);
			y += h;
		}
	}
}
