using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>Bosses at the right edge of the book: a leather board with five plates, each unfolds a list of coloured rows.</summary>
internal static partial class Book
{
	private static readonly string[] groups = { "pre", "hard", "final", "souls", "forces" };
	private static readonly float[] fold = new float[5];
	private static int unfolded = -2, menuFor = -2;
	private const float HeadH = 44, MenuTop = 10, MenuBottom = 604, RowH = 38, Rim = 9;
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
		// one board, as high as everything on it. Its left end goes under the cover, so that no gap is seen
		(panelTop, panelBottom) = (MenuTop, MenuTop + Rim * 2 + groups.Length * HeadH + tall.Sum());
		Crisp(() =>
		{
			Nine("Board", W - 26 + 3, panelTop + 4, w + 34, panelBottom - panelTop, Color.Black * .30f);
			Nine("Board", W - 26, panelTop, w + 34, panelBottom - panelTop, Color.White);
		});
		float y = panelTop + Rim;
		listH = 0;
		for (int g = 0; g < groups.Length; g++)
		{
			Header(g, y, w, lists[g].Count > 0);
			y += HeadH;
			if (tall[g] <= 0)
				continue;
			if (g == unfolded)
				(listY, listH) = (y, tall[g]);
			float top = y, up = g == unfolded ? scroll : 0;
			var rows = lists[g];
			bool still = fold[g] > .9f;
			Window(W - 24, top, w + 34, tall[g], () =>
			{
				for (int n = 0; n < rows.Count; n++)
					if ((n + 1) * RowH - up > 0 && n * RowH - up < tall[g])
						Row(rows[n], top + n * RowH - up, w, still, top, top + tall[g]);
			});
			y += tall[g];
		}
		if (extra > 1 && fold[Math.Max(0, unfolded)] > .9f)
			Slider(w);
	}

	private static float panelTop, panelBottom;

	private static int scrolled = -3;

	/// <summary>A groove with a golden bead: there is more above or below.</summary>
	private static void Slider(float w)
	{
		float x = W + w - 10, top = listY + 2, len = listH - 4, bead = Math.Max(34, len * listH / (listH + extra)), at = top + (len - bead) * scroll / extra;
		bool h = In(x - 6, listY, 18, listH);
		if (h && Main.mouseLeft)
			scrollTo = Math.Clamp(((Main.mouseY - O.Y) / K - top - bead / 2) / Math.Max(1, len - bead), 0, 1) * extra;
		Crisp(() =>
		{
			Nine("Board", x - 3, top, 12, len, new Color(120, 96, 88), 4);
			Nine("Bead", x - 3, at, 12, bead, h ? Color.White : new Color(236, 226, 214), 6);
		});
	}

	/// <summary>The wheel over the list moves the list and not the pages.</summary>
	private static bool MenuWheel(int wheel)
	{
		if (!In(W - 4, MenuTop, MenuWidth + 26, MenuBottom - MenuTop))
			return false;
		scrollTo = Math.Clamp(scrollTo - Math.Sign(wheel) * RowH * 2, 0, extra);
		return true;
	}

	private static void Header(int g, float y, float w, bool any)
	{
		bool h = In(W - 4, y, w + 4, HeadH), on = unfolded == g;
		Crisp(() => Nine(on && any ? "PlateOn" : "Plate", W - 12, y + 1, w + 12, HeadH - 4, any ? h ? new Color(255, 236, 226) : Color.White : new Color(150, 140, 140), 14));
		Symbol("menu_" + groups[g], W + 25, y + HeadH / 2, 32, any ? null : Color.Black * .55f);
		if (w > 120)
		{
			string s = FargoGuide.T("Menu_" + groups[g]);
			float room = w - 88, sc = Math.Min(1.02f, 1.02f * room / Width(s, 1.02f));
			var c = any ? on || h ? new Color(255, 222, 92) : new Color(238, 204, 150) : new Color(150, 120, 116);
			// golden letters with a dark edge, as on the buttons of the game
			Text(s, W + 48.5f, y + HeadH / 2 - 9 * sc, sc, new Color(44, 4, 16));
			Text(s, W + 47, y + HeadH / 2 - 10.5f * sc, sc, c);
			Crisp(() => Folder(fold[g], W + w - 24, y + HeadH / 2 - 1, any ? Color.White : new Color(120, 110, 110)));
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

	/// <param name="from">Upper edge of the window with the list.</param>
	private static void Row(int c, float y, float w, bool active, float from, float to)
	{
		var ch = GuideData.Chapters[c];
		bool cur = Card == 0 && c == Chapter, h = active && In(W - 4, Math.Max(y, from), w + 4, Math.Min(y + RowH, to) - Math.Max(y, from)) && !In(W + w - 16, from, 18, extra > 1 ? to - from : 0);
		bool done = ch.ev < 2 && Progress.Done(ch) && ch.k != "start" && ch.k != "hm", ev = ch.ev == 1, news = !GuidePlayer.Local.Seen("open:" + ch.k);
		// the row has the colour of its chapter mixed with the leather, the one under the mouse and the open one are lighter
		var col = Color.Lerp(Color.Lerp(Tint(ch.k), new Color(214, 186, 152), .30f), new Color(255, 250, 238), cur ? .55f : h ? .42f : .18f);
		// events stand a little to the right under the boss that opens them
		float ox = ev ? 15 : 0, x = W - 8 + ox, wide = w + 4 - ox - (extra > 1 ? 11 : 0);
		Crisp(() =>
		{
			Nine("Row", x, y + 1, wide, RowH - 2, col);
			if (news)
				Nine("Row", x, y + 1, wide, RowH - 2, Color.White * (.22f + .18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5)));
			if (cur || h)
				Nine("Frame", x, y + 1, wide, RowH - 2, cur ? Color.White : Color.White * .55f, 8);
		});
		Icon(c, W + 25 + ox, y + RowH / 2, cur || h ? 32 : 30);
		if (w > 120)
		{
			float room = w - 76 - ox - (done ? 22 : 0), big = ev ? .90f : .98f, s = Math.Min(big, big * room / Width(ch.Name, big));
			// what nobody has to do is written paler
			Text(ch.Name, W + 47 + ox, y + RowH / 2 - 11.5f * s, s, cur ? Red : ev && RoadMap.Need(ch.k) == "free" ? Ink * .72f : Ink);
			if (done)
				Crisp(() => Img(Tex("Check"), W + w - 40, y + RowH / 2 - 8, 22, 16, Color.White));
		}
		string need = ev ? RoadMap.Need(ch.k) : null;
		if (!h)
			return;
		HoverText = ch.Name + (Progress.Done(ch) ? "" : "\n" + FargoGuide.T(ev ? "NotBeatenEvent" : "NotBeaten")) + (need != null ? "\n" + FargoGuide.T("NeedTip_" + need) : "");
		if (Clicked())
			Go(c);
	}
}
