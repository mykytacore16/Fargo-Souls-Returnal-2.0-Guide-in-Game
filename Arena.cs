using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>One kind of arena: how hard it is to build, how much it helps at every stage, what it takes and how it looks.</summary>
internal class ArenaKind
{
	public string k;
	public string[] name, t;
	/// <summary>1 to 3 hammers: how much work it is.</summary>
	public int hard;
	/// <summary>0 to 3 for the four stages of the game. 0: it cannot be built yet.</summary>
	public int[] eff;
	/// <summary>Why it is so, one sentence for every stage.</summary>
	public string[][] why;
	/// <summary>Things and how many of them.</summary>
	public List<Need> need;
	public Scheme scheme;
	public List<string[]> l;
	public class Need { public string i; public string[] n; }

	/// <summary>Before the evil boss, before Hardmode, before Plantera, after her.</summary>
	public static int Stage => Progress.Down("262") ? 3 : Main.hardMode ? 2 : Progress.Down("4") && (Progress.Down("13") || Progress.Down("266")) ? 1 : 0;

	private static string picked;
	private static int pickedAt = -1;
	public static bool Open;
	/// <summary>The one the reader chose, or the best for the present stage: the most useful, and of those the easiest.</summary>
	public static ArenaKind Now(List<ArenaKind> l) => pickedAt == Stage && l.Find(a => a.k == picked) is { } a ? a : l.OrderByDescending(q => q.eff[Stage]).ThenBy(q => q.hard).First();
	public static void Pick(string k)
	{
		(picked, pickedAt, Open) = (k, Stage, false);
		Book.Fresh();
	}
	public static string Key => picked + pickedAt + Stage;
}

/// <summary>A list that opens under the mouse: which arena to show, how hard it is and how much it helps now and later.</summary>
internal class ArenaPicker : Block
{
	private readonly List<ArenaKind> all;
	private readonly ArenaKind now;
	private readonly List<string> why, text;
	private const float RowH = 34, S = .94f;
	public ArenaPicker(List<ArenaKind> all, float w)
	{
		this.all = all;
		now = ArenaKind.Now(all);
		W = w;
		text = Fit(Lesson.In(now.t), w, .90f);
		why = Fit(Lesson.In(now.why[ArenaKind.Stage]), w, .86f);
		H = 46 + text.Count * 21 + 8 + 74 + why.Count * 20 + 6;
	}

	private static void Hammers(int n, float x, float y, float a = 1)
	{
		for (int i = 0; i < 3; i++)
		{
			var at = new Vector2(x + i * 19 + 10, y + 10);
			var c = i < n ? Color.White * a : new Color(120, 100, 90) * .22f * a;
			Book.Over(() => Book.Medal("Hammer", at.X, at.Y, c));
		}
	}

	/// <summary>Three circles, the filled ones tell how much it helps.</summary>
	private static void Dots(int n, float x, float y, int seed, Color c)
	{
		if (n == 0)
		{
			Book.Text(FargoGuide.T("ArenaEarly"), x, y - 2, .74f, Book.Faded);
			return;
		}
		// the same rings as for weapons, a little larger
		for (int i = 0; i < 3; i++)
		{
			float cx = x + i * 17;
			if (i < n)
				for (int k = 0; k < 4; k++)
					Book.Line(new[] { new Vector2(cx + 1.5f + k * 2.7f, y + 12.5f), new Vector2(cx + 4f + k * 2.7f, y + 3.5f) }, c, 2.4f, seed + i * 3 + k, .1f);
			Book.Ring(cx, y + 1.5f, 13.5f, 13.5f, i < n ? c : Book.Faded * .7f, 1.4f, seed + i, 1.1f);
		}
	}
	private static Color Tone(int n) => n switch { 3 => Book.Green, 2 => new Color(168, 112, 20), 1 => Book.Red, _ => Book.Faded };

	public override void Draw(float x, float y)
	{
		int stage = ArenaKind.Stage;
		// the box with the chosen one
		float bw = 300;
		bool on = Book.In(x, y, bw, RowH);
		Book.Blot(x - 5, y - 4, bw + 10, RowH + 8, 4, on ? .55f : .38f);
		Book.Frame(x, y, bw, RowH, on ? Book.Red : Book.Accent, 2f, 6);
		Book.Text(Lesson.In(now.name), x + 12, y + 5, S, on ? Book.Red : Book.Accent);
		Hammers(now.hard, x + bw - 98, y + 7);
		Book.Line(new[] { new Vector2(x + bw - 27, y + (ArenaKind.Open ? 21 : 13)), new Vector2(x + bw - 19, y + (ArenaKind.Open ? 13 : 21)), new Vector2(x + bw - 11, y + (ArenaKind.Open ? 21 : 13)) }, on ? Book.Red : Book.Accent, 2.4f, 3, .3f);
		if (on && !ArenaKind.Open)
			Book.Whisper(FargoGuide.T("ArenaPickTip"));
		if (Book.Press(x, y, bw, RowH))
		{
			ArenaKind.Open = !ArenaKind.Open;
			Terraria.Audio.SoundEngine.PlaySound(SoundID.MenuTick);
		}
		if (ArenaKind.Open)
		{
			// the list lies over the page, its clicks come first
			for (int i = 0; i < all.Count; i++)
				if (Book.Press(x, y + RowH + 6 + i * RowH, bw + 90, RowH))
				{
					ArenaKind.Pick(all[i].k);
					Terraria.Audio.SoundEngine.PlaySound(SoundID.MenuTick);
					return;
				}
			Book.Over(() => List(x, y + RowH + 4, bw + 90, stage));
		}
		float ty = y + 46;
		Text(text, x, ty, .90f, 21, Book.Ink);
		ty += text.Count * 21 + 8;
		// how much it helps at every stage
		string[] names = { "ArenaS0", "ArenaS1", "ArenaS2", "ArenaS3" };
		float cell = W / 4;
		for (int i = 0; i < 4; i++)
		{
			float cx = x + i * cell;
			string s = FargoGuide.T(names[i]);
			float scale = Math.Min(.78f, .78f * (cell - 10) / Math.Max(1, Book.Width(s, .78f)));
			if (i == stage)
				Book.Blot(cx - 6, ty - 4, cell + 2, 50, 9, .42f);
			Book.Text(s, cx, ty, scale, i == stage ? Book.Accent : Book.Faded);
			if (i == stage)
				Book.Under(cx, ty + 17, Book.Width(s, scale), Book.Accent, 1.5f, i);
			Dots(now.eff[i], cx, ty + 23, i * 5 + now.hard, Tone(now.eff[i]));
		}
		Text(why, x, ty + 54, .86f, 20, Tone(now.eff[stage]));
	}

	private void List(float x, float y, float w, int stage)
	{
		var pix = Book.Tex("Pixel");
		float h = all.Count * RowH + 4;
		Book.Img(pix, x + 3, y + 5, w, h, Color.Black * .20f);
		Book.Img(pix, x, y, w, h, new Color(250, 244, 226));
		Book.Frame(x, y, w, h, Book.Accent, 1.8f, 8);
		for (int i = 0; i < all.Count; i++)
		{
			float ry = y + 2 + i * RowH;
			bool on = Book.In(x, ry, w, RowH);
			if (on)
				Book.Img(pix, x + 3, ry + 1, w - 6, RowH - 2, Book.Accent * .14f);
			Book.Text(Lesson.In(all[i].name), x + 12, ry + 6, .90f, on || all[i] == now ? Book.Red : Book.Ink);
			Hammers(all[i].hard, x + 202, ry + 7);
			Dots(all[i].eff[stage], x + 290, ry + 9, i * 7 + 3, Tone(all[i].eff[stage]));
		}
	}
}

/// <summary>What has to be brought for the building: things in a row, how many of each and where from.</summary>
internal class ArenaNeed : Block
{
	private readonly List<(int type, List<string> n)> l;
	private readonly int per;
	private readonly float cell, row;
	private const float Box = 40;
	public override IEnumerable<int> Things => l.Select(q => q.type);
	public ArenaNeed(List<ArenaKind.Need> need, float w)
	{
		W = w;
		per = w > 330 ? 5 : 3;
		if (need.Count < per)
			per = need.Count;
		cell = w / per;
		l = need.Select(q => (GuideData.Item(q.i), Fit(Lesson.In(q.n), cell - 6, .74f))).Where(q => q.Item1 > 0).ToList();
		row = Box + 6 + l.Max(q => q.Item2.Count) * 16.5f + 6;
		H = (l.Count + per - 1) / per * row + 2;
	}
	public override void Draw(float x, float y)
	{
		for (int i = 0; i < l.Count; i++)
		{
			float cx = x + i % per * cell + cell / 2, cy = y + i / per * row;
			if (i % 3 != 1)
				Book.Blot(cx - 25, cy - 3, 50, 46, i, .28f);
			Book.Thing(l[i].type, cx - Box / 2, cy, Box, Box);
			for (int q = 0; q < l[i].n.Count; q++)
				Book.Text(l[i].n[q], cx - Book.Width(l[i].n[q], .74f) / 2, cy + Box + 5 + q * 16.5f, .74f, Book.Ink);
		}
	}
}
