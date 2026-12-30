using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>Bosses at the right edge of the book: five headers, each unfolds a list of coloured tabs.</summary>
internal static partial class Book
{
	private static readonly string[] groups = { "pre", "hard", "final", "souls", "forces" };
	private static readonly float[] fold = new float[5];
	private static int unfolded = -2, menuFor = -2;
	private const float HeadH = 40, MenuTop = 14, MenuBottom = 592, RowH = 38, Rim = 5;
	/// <summary>How far the open list is scrolled, where it stands on the screen and how much of it does not fit.</summary>
	private static float scroll, scrollTo, listY, listH, extra;

	/// <summary>How far the list sticks out of the book. On a narrow screen only the icons are left.</summary>
	private static float MenuWidth => Math.Clamp((Main.screenWidth - O.X) / K - W - 10, 46, 212);

	private static int GroupOf(int chapter) => Array.FindIndex(GuideData.Menu, l => l.Contains(chapter));

	private static void Menu()
	{
		if (menuFor != Chapter)
		{
			menuFor = Chapter;
			// the list with the open chapter is always unfolded
			if (GroupOf(Chapter) is var at and >= 0)
				unfolded = at;
			else if (unfolded == -2)
				unfolded = GroupOf(CurrentChapter());
			if (openAnim < .2f)
				for (int g = 0; g < fold.Length; g++)
					fold[g] = g == unfolded ? 1 : 0;
		}
		var lists = GuideData.Menu.Select(l => l.Where(Progress.Unlocked).ToList()).ToArray();
		float room = MenuBottom - MenuTop - groups.Length * HeadH - Rim * 2, w = MenuWidth;
		if (unfolded != scrolled)
		{
			// a list opens at the chapter that is being read
			scrolled = unfolded;
			int at = unfolded >= 0 ? lists[unfolded].IndexOf(Chapter) : -1;
			scroll = scrollTo = at < 0 ? 0 : at * RowH - room / 2 + RowH / 2;
		}
		extra = unfolded >= 0 ? Math.Max(0, lists[unfolded].Count * RowH - room) : 0;
		scrollTo = Math.Clamp(scrollTo, 0, extra);
		Glide(ref scroll, Math.Clamp(scrollTo, 0, extra), .25f);
		var tall = new float[groups.Length];
		for (int g = 0; g < groups.Length; g++)
		{
			Glide(ref fold[g], g == unfolded ? 1 : 0, .22f);
			if (fold[g] < .003f) fold[g] = 0;
			if (fold[g] > .997f) fold[g] = 1;
			tall[g] = Math.Min(room, lists[g].Count * RowH) * fold[g];
		}
		// one piece of cloth, as high as everything on it
		(panelTop, panelBottom) = (MenuTop, MenuTop + Rim * 2 + groups.Length * HeadH + tall.Sum());
		Alpha *= .30f;
		Cloth(0, panelTop, panelBottom, w, Color.Black, 3, 4);
		Alpha /= .30f;
		float y = panelTop + Rim;
		listH = 0;
		for (int g = 0; g < groups.Length; g++)
		{
			Header(g, y, w, lists[g].Count > 0, g == 0, g == groups.Length - 1 && tall[g] == 0);
			y += HeadH;
			if (tall[g] <= 0)
				continue;
			if (g == unfolded)
				(listY, listH) = (y, tall[g]);
			float top = y, up = g == unfolded ? scroll : 0;
			var rows = lists[g];
			bool end = g == groups.Length - 1, still = fold[g] > .9f;
			Window(W - 24, top, w + 34, tall[g], () =>
			{
				for (int n = 0; n < rows.Count; n++)
					if ((n + 1) * RowH - up > 0 && n * RowH - up < tall[g])
						Row(rows[n], top + n * RowH - up, w, still, top, top + tall[g], n, end && n == rows.Count - 1);
			});
			Divide(top, w, 2.4f, .80f);
			y += tall[g];
		}
		// the seam goes around everything, so the panel is one thing and not a pile of strips
		Cloth(1, panelTop, panelBottom, w, Color.White);
		if (extra > 1 && fold[Math.Max(0, unfolded)] > .9f)
			Slider(w);
	}

	private static float panelTop, panelBottom;

	/// <summary>A piece of the panel between two heights. The texture has a top, a middle that repeats and a bottom, two dots for one unit.</summary>
	/// <param name="layer">0: the cloth, 1: its seam and stitches.</param>
	private static void Cloth(int layer, float from, float to, float w, Color c, float dx = 0, float dy = 0)
	{
		var t = Tex("Panel");
		const int half = 440, cap = 120, middle = 240;
		// its left end goes under the cover, so that no gap is seen
		float y = from, left = W - 22, wide = w + 29;
		while (y < to - .01f)
		{
			float end;
			int sy;
			if (y < panelTop + cap / 2 - .01f && y < panelBottom - cap / 2)
			{
				end = Math.Min(to, panelTop + cap / 2);
				sy = (int)MathF.Round((y - panelTop) * 2);
			}
			else if (y >= panelBottom - cap / 2 - .01f)
			{
				end = to;
				sy = cap + middle + (int)MathF.Round((y - panelBottom + cap / 2) * 2);
			}
			else
			{
				int at = (int)MathF.Round((y - panelTop - cap / 2) * 2) % middle;
				end = Math.Min(Math.Min(to, panelBottom - cap / 2), y + (middle - at) / 2f);
				sy = cap + at;
			}
			int sh = Math.Max(1, (int)MathF.Round((end - y) * 2));
			Img(t, left + dx, y + dy, wide, end - y, c, new Rectangle(layer * half, sy, half, sh));
			y = end;
		}
	}

	private static int scrolled = -3;

	/// <summary>Line with a bead at the edge of the list and two small arrows: there is more above or below.</summary>
	private static void Slider(float w)
	{
		float x = W + w - 10, top = listY + 5, len = listH - 10, bead = Math.Max(34, len * listH / (listH + extra)), at = top + (len - bead) * scroll / extra;
		bool h = In(x - 6, listY, 16, listH);
		if (h && Main.mouseLeft)
			scrollTo = Math.Clamp(((Main.mouseY - O.Y) / K - top - bead / 2) / Math.Max(1, len - bead), 0, 1) * extra;
		var pix = Tex("Pixel");
		Img(pix, x, top, 3.6f, len, Ink * .20f);
		Img(pix, x - .6f, at, 4.8f, bead, Ink * (h ? .85f : .60f));
	}

	/// <summary>The wheel over the list moves the list and not the pages.</summary>
	private static bool MenuWheel(int wheel)
	{
		if (!In(W - 4, MenuTop, MenuWidth + 26, MenuBottom - MenuTop))
			return false;
		scrollTo = Math.Clamp(scrollTo - Math.Sign(wheel) * RowH * 2, 0, extra);
		return true;
	}

	private static Color Band(int g) => g switch { 0 => new(186, 216, 140), 1 => new(240, 166, 198), 2 => new(142, 214, 206), 3 => new(196, 172, 240), _ => new(246, 204, 118) };

	private static void Header(int g, float y, float w, bool any, bool first, bool last)
	{
		bool h = In(W - 4, y, w + 4, HeadH), on = unfolded == g;
		var c = Color.Lerp(Band(g), h && any ? Color.White : new Color(90, 60, 60), any ? h ? .28f : 0 : .45f);
		Cloth(0, first ? panelTop : y, last ? panelBottom : y + HeadH, w, c);
		Divide(y, w, 2.4f, .80f, first);
		Symbol("menu_" + groups[g], W + 25, y + HeadH / 2, 34, any ? null : Color.Black * .55f);
		if (w > 120)
		{
			string s = FargoGuide.T("Menu_" + groups[g]);
			float room = w - 88, sc = Math.Min(1.06f, 1.06f * room / Width(s, 1.06f));
			Text(s, W + 47, y + HeadH / 2 - 12 * sc, sc, any ? Ink : Ink * .6f);
			Folder(fold[g], W + w - 24, y + HeadH / 2, any ? Ink : Ink * .5f);
		}
		Flush();
		if (!h)
			return;
		HoverText = FargoGuide.T("Menu_" + groups[g]) + "\n" + FargoGuide.T(any ? on ? "MenuFold" : "MenuUnfold" : "MenuLocked");
		if (!any || !Clicked())
			return;
		unfolded = on ? -1 : g;
		SoundEngine.PlaySound(SoundID.MenuTick);
	}

	/// <summary>Straight line between two colours, the same from edge to edge.</summary>
	private static void Divide(float y, float w, float thick, float a, bool none = false)
	{
		if (!none)
			Img(Tex("Pixel"), W - 20, y - thick / 2, w + 22, thick, new Color(58, 30, 22) * a);
	}

	/// <param name="from">Upper edge of the window with the list.</param>
	private static void Row(int c, float y, float w, bool active, float from, float to, int n, bool last)
	{
		var ch = GuideData.Chapters[c];
		bool cur = Card == 0 && c == Chapter, h = active && In(W - 4, Math.Max(y, from), w + 4, Math.Min(y + RowH, to) - Math.Max(y, from)) && !In(W + w - 16, from, 16, extra > 1 ? to - from : 0);
		bool done = ch.ev < 2 && Progress.Done(ch) && ch.k != "start" && ch.k != "hm", ev = ch.ev == 1;
		var tint = Tint(ch.k);
		// the band has the colour of its chapter, the one under the mouse and the open one are lighter
		var col = Color.Lerp(tint, new Color(255, 250, 238), cur ? .62f : h ? .52f : .34f);
		float a = Math.Max(y, from), b = Math.Min(last ? panelBottom : y + RowH, last ? panelBottom : to);
		Cloth(0, a, Math.Max(a + .5f, b), w, col);
		Divide(y, w, 1.3f, n == 0 ? 0 : .34f);
		if (!GuidePlayer.Local.Seen("open:" + ch.k))
			Img(Tex("Pixel"), W - 16, y + 1, w + 11, RowH - 2, Color.White * (.22f + .18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5)));
		// frame in the colour of the chapter around the chosen one
		if (cur || h)
		{
			var edge = Color.Lerp(tint, new Color(60, 20, 30), cur ? .34f : .12f);
			float th = cur ? 3.4f : 2.2f, x0 = W + 3, x1 = W + w - (extra > 1 ? 16 : 9), y0 = y + 2.4f, y1 = y + RowH - 2.4f;
			var pix = Tex("Pixel");
			Img(pix, x0, y0, x1 - x0, th, edge);
			Img(pix, x0, y1 - th, x1 - x0, th, edge);
			Img(pix, x0, y0, th, y1 - y0, edge);
			Img(pix, x1 - th, y0, th, y1 - y0, edge);
		}
		// events stand a little to the right under the boss that opens them
		float ox = ev ? 15 : 0;
		if (ev && w > 120)
			Line(new[] { new Vector2(W + 15, y - 2), new Vector2(W + 15, y + RowH * .52f), new Vector2(W + 22, y + RowH * .52f) }, Ink * .75f, 1.7f, c, .2f);
		Icon(c, W + 25 + ox, y + RowH / 2, cur || h ? 34 : 32);
		if (w > 120)
		{
			float room = w - 74 - ox - (done ? 22 : 0), big = ev ? .90f : .98f, s = Math.Min(big, big * room / Width(ch.Name, big));
			// what nobody has to do is written paler
			Text(ch.Name, W + 47 + ox, y + RowH / 2 - 11.5f * s, s, cur ? Red : ev && RoadMap.Need(ch.k) == "free" ? Ink * .72f : Ink);
			if (done)
				Img(Tex("Check"), W + w - 38, y + RowH / 2 - 8, 19, 15.2f, Color.White);
		}
		string need = ev ? RoadMap.Need(ch.k) : null;
		if (!h)
			return;
		HoverText = ch.Name + (Progress.Done(ch) ? "" : "\n" + FargoGuide.T(ev ? "NotBeatenEvent" : "NotBeaten")) + (need != null ? "\n" + FargoGuide.T("NeedTip_" + need) : "");
		if (Clicked())
			Go(c);
	}
}
