using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>Bosses at the right edge of the book: a flap of the cover with five wide tongues, each unfolds a list of coloured ones.</summary>
internal static partial class Book
{
	private static readonly string[] groups = { "pre", "hard", "final", "souls", "forces" };
	private static readonly float[] fold = new float[5];
	private static int unfolded = -2, menuFor = -2;
	private const float MenuTop = 16, MenuBottom = 600;
	/// <summary>Everything is counted in square dots of the shell. A header is 18 high and its end is a half circle; around it lie 7 of leather on all sides, so the corner of the flap has the same centre.</summary>
	private const int HeadC = 18, ItemC = 16, Between = 2, Round = 7;
	private static float HeadH => (HeadC + Between) * U;
	private static float RowH => (ItemC + Between) * U;
	/// <summary>How far the open list is scrolled, where it stands on the screen and how much of it does not fit.</summary>
	private static float scroll, scrollTo, listY, listH, extra;

	/// <summary>How far the list sticks out of the book. On a narrow screen only the icons are left.</summary>
	private static float MenuWidth => Math.Clamp((Main.screenWidth - O.X) / K - W - 26, 46, 200);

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
		// only whole rows are seen, none is cut in the middle
		float room = MathF.Floor((MenuBottom - MenuTop - groups.Length * HeadH - (Round * 2 - Between) * U) / RowH) * RowH, w = Lay(W + MenuWidth, O.X) - W;
		if (unfolded != scrolled)
		{
			// a list opens at the chapter that is being read
			scrolled = unfolded;
			int at = unfolded >= 0 ? lists[unfolded].IndexOf(Chapter) : -1;
			scroll = scrollTo = at < 0 ? 0 : MathF.Round((at * RowH - room / 2 + RowH / 2) / RowH) * RowH;
		}
		extra = unfolded >= 0 ? Math.Max(0, lists[unfolded].Count * RowH - room) : 0;
		scrollTo = Math.Clamp(scrollTo, 0, extra);
		Glide(ref scroll, MathF.Round(Math.Clamp(scrollTo, 0, extra) / RowH) * RowH, .25f);
		var tall = new float[groups.Length];
		for (int g = 0; g < groups.Length; g++)
		{
			Glide(ref fold[g], g == unfolded ? 1 : 0, .22f);
			if (fold[g] < .003f) fold[g] = 0;
			if (fold[g] > .997f) fold[g] = 1;
			tall[g] = Math.Min(room, lists[g].Count * RowH) * fold[g];
		}
		float u = U;
		panelTop = Lay(MenuTop, O.Y);
		panelBottom = panelTop + groups.Length * HeadH + tall.Sum() + (Round * 2 - Between) * u;
		// a flap of the cover lies under all tongues: the same leather with a thin golden line. Its left end goes under the book
		Crisp(() =>
		{
			Tongue("Back", W - 22, panelTop + 2 * u, w + 22 + (Round + 1) * u, panelBottom - panelTop, Color.Black * .30f);
			Tongue("Back", W - 24, panelTop, w + 24 + Round * u, panelBottom - panelTop, Color.White);
		});
		float y = panelTop + Round * u;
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
		float x = W + w - 6 * U, top = listY + 2, len = listH - 4, bead = Math.Max(34, len * listH / (listH + extra)), at = top + (len - bead) * scroll / extra;
		bool h = In(x - 3, listY, 16, listH);
		if (h && Main.mouseLeft)
			scrollTo = Math.Clamp(((Main.mouseY - O.Y) / K - top - bead / 2) / Math.Max(1, len - bead), 0, 1) * extra;
		Crisp(() =>
		{
			Nine("Board", x, top, 5 * U, len, new Color(120, 96, 88), 4);
			Nine("Bead", x, at, 5 * U, bead, h ? Color.White : new Color(236, 226, 214), 6);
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

	private static Color Band(int g) => g switch { 0 => new(186, 216, 140), 1 => new(240, 166, 198), 2 => new(142, 214, 206), 3 => new(196, 172, 240), _ => new(246, 204, 118) };

	private static void Header(int g, float y, float w, bool any)
	{
		bool h = In(W - 4, y, w + 4, HeadH), on = unfolded == g;
		var band = Color.Lerp(Band(g), h && any ? Color.White : new Color(90, 60, 60), any ? h ? .28f : 0 : .45f);
		float mid = y + HeadC * U / 2;
		Crisp(() => Flap("TabLong", W - 22, y, w + 22, HeadC * U, band, false));
		Symbol("menu_" + groups[g], W + 24, mid, 30, any ? null : Color.Black * .55f);
		if (w > 150)
		{
			string s = FargoGuide.T("Menu_" + groups[g]);
			float room = w - 86, sc = Math.Min(.97f, .97f * room / Width(s, .97f));
			Text(s, W + 44, mid - 11.2f * sc, sc, any ? Ink : Ink * .6f);
			// the arrow stands in the centre of the round end
			Crisp(() => Folder(fold[g], W + w - HeadC * U / 2, mid, any ? Ink : Ink * .5f));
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
		// the tongue has the colour of its chapter, the one under the mouse and the open one are lighter
		var col = Color.Lerp(Tint(ch.k), new Color(255, 250, 238), cur ? .56f : h ? .46f : .26f);
		// events stand a little to the right under the boss that opens them
		float ox = ev ? 15 : 0, x = ev ? W + 6 : W - 22, end = W + w - (extra > 1 ? 8 : 3) * U, wide = end - x, tall = ItemC * U, mid = y + tall / 2;
		Crisp(() =>
		{
			Flap(ev ? "Pill" : "Tab", x, y, wide, tall, col, cur);
			if (news)
				Tongue(ev ? "Pill" : "Tab", x, y, wide, tall, Color.White * (.22f + .18f * MathF.Sin(Main.GlobalTimeWrappedHourly * 5)));
		});
		Icon(c, W + 24 + ox, mid, cur || h ? 28 : 26);
		if (w > 150)
		{
			float room = w - 72 - ox - (done ? 22 : 0), big = ev ? .84f : .90f, s = Math.Min(big, big * room / Width(ch.Name, big));
			// what nobody has to do is written paler
			Text(ch.Name, W + 44 + ox, mid - 11.2f * s, s, cur ? Red : ev && RoadMap.Need(ch.k) == "free" ? Ink * .72f : Ink);
			if (done)
				Crisp(() => Piece("Check", end - 9 * U, mid, Color.White));
		}
		string need = ev ? RoadMap.Need(ch.k) : null;
		if (!h)
			return;
		HoverText = ch.Name + (Progress.Done(ch) ? "" : "\n" + FargoGuide.T(ev ? "NotBeatenEvent" : "NotBeaten")) + (need != null ? "\n" + FargoGuide.T("NeedTip_" + need) : "");
		if (Clicked())
			Go(c);
	}
}
