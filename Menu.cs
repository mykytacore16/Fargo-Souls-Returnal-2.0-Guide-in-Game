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
	/// <summary>Another chapter was opened: its row has to be in sight.</summary>
	private static bool sought;
	private const float MenuTop = 16, MenuBottom = 600;
	/// <summary>Everything is counted in square dots of the shell. A header is 18 high and its end is a half circle; around it lie 7 of leather on all sides, so the corner of the flap has the same centre.</summary>
	private const int HeadC = 18, ItemC = 16, Between = 2, Round = 7;
	private static float HeadH => (HeadC + Between) * U;
	private static float RowH => (ItemC + Between) * U;
	/// <summary>How far the open list is scrolled, where it stands on the screen and how much of it does not fit.</summary>
	private static float scroll, scrollTo, listY, listH, extra;

	/// <summary>How far the list sticks out of the book. On a narrow screen only the icons are left.</summary>
	private static float MenuWidth => Math.Max(Slim, FullWidth);
	/// <summary>Only the icons look out until the mouse comes.</summary>
	private const float Slim = 48;
	/// <summary>0: only icons, 1: the whole list is out.</summary>
	private static float unrolled;
	private static bool Roomy => FullWidth > 120;
	private static bool OverMenu => In(W - 14, panelTop, panelRight - W + 20, panelBottom - panelTop);
	private static float panelRight;
	private static float FullWidth => Math.Clamp((Main.screenWidth - O.X) / K - W - 26, Slim, 190);

	private static int GroupOf(int chapter) => Array.FindIndex(GuideData.Menu, l => l.Contains(chapter));

	private static void Menu()
	{
		if (menuFor != Chapter)
		{
			menuFor = Chapter;
			sought = true;
			// the list with the open chapter is always unfolded
			if (GroupOf(Chapter) is var at and >= 0)
				unfolded = at;
			else if (unfolded == -2)
				unfolded = GroupOf(CurrentChapter());
			if (opening < 1)
				for (int g = 0; g < fold.Length; g++)
					fold[g] = g == unfolded ? 1 : 0;
		}
		var lists = GuideData.Menu.Select(l => l.Where(Progress.Unlocked).ToList()).ToArray();
		// only whole rows are seen, none is cut in the middle
		float room = MathF.Floor((MenuBottom - MenuTop - groups.Length * HeadH - (Round * 2 - Between) * U) / RowH) * RowH;
		Glide(ref unrolled, Roomy && opening >= 1 && OverMenu ? 1 : 0, .22f);
		if (unrolled < .004f) unrolled = 0;
		if (unrolled > .996f) unrolled = 1;
		float w = Lay(W + MathHelper.Lerp(Slim, MenuWidth, unrolled), O.X) - W;
		panelRight = W + w + Round * U;
		if (unfolded != scrolled)
		{
			// a list opens at the chapter that is being read
			scrolled = unfolded;
			int at = unfolded >= 0 ? lists[unfolded].IndexOf(Chapter) : -1;
			scroll = scrollTo = at < 0 ? 0 : MathF.Round((at * RowH - room / 2 + RowH / 2) / RowH) * RowH;
		}
		extra = unfolded >= 0 ? Math.Max(0, lists[unfolded].Count * RowH - room) : 0;
		if (sought && unfolded >= 0 && lists[unfolded].IndexOf(Chapter) is var line and >= 0 && (line * RowH < scrollTo - 1 || (line + 1) * RowH > scrollTo + room + 1))
			scrollTo = MathF.Round((line * RowH - room / 2 + RowH / 2) / RowH) * RowH;
		sought = false;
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
			float gone = g == unfolded ? scrollTo : 0;
			bool Shown(int n) => g == unfolded && n * RowH >= gone - 1 && (n + 1) * RowH <= gone + room + 1;
			Header(g, y, w, lists[g].Count > 0, Enumerable.Range(0, lists[g].Count).Any(n => !Shown(n) && Hints.Why(lists[g][n]) != null));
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
		if (extra > 1 && unrolled > .5f && fold[Math.Max(0, unfolded)] > .9f)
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
		if (!OverMenu)
			return false;
		scrollTo = Math.Clamp(scrollTo - Math.Sign(wheel) * RowH * 3, 0, extra);
		return true;
	}

	private const float IconAt = 16, NameAt = 38;
	/// <summary>A name comes into sight as soon as its tongue is long enough for it.</summary>
	private static float Fits(float w, float need) => Math.Clamp((w - need) / 14 + 1, 0, 1);

	private static Color Band(int g) => g switch { 0 => new(186, 216, 140), 1 => new(240, 166, 198), 2 => new(142, 214, 206), 3 => new(196, 172, 240), _ => new(246, 204, 118) };

	/// <summary>A green sign: this is worth reading and has not been read.</summary>
	private static void Badge(float cx, float cy)
	{
		// it lies above the picture
		Flush();
		Crisp(() => Medal("Hint", cx, cy, Color.White));
	}

	/// <param name="inside">Something in this list is worth reading, but it cannot be seen now.</param>
	private static void Header(int g, float y, float w, bool any, bool inside)
	{
		bool h = In(W - 4, y, w + 4, HeadH), on = unfolded == g;
		var band = Color.Lerp(Band(g), h && any ? Color.White : new Color(90, 60, 60), any ? h ? .28f : 0 : .45f);
		float mid = y + HeadC * U / 2;
		Crisp(() => Flap("TabLong", W - 22, y, w + 22, HeadC * U, band, false));
		Symbol("menu_" + groups[g], W + IconAt + 1, mid, 26, any ? null : Color.Black * .55f);
		if (Roomy && unrolled > 0)
		{
			string s = FargoGuide.T("Menu_" + groups[g]);
			float room = MenuWidth - 79, sc = Math.Min(.97f, .97f * room / Width(s, .97f));
			Text(s, W + NameAt, mid - 10.4f * sc, sc, (any ? Ink : Ink * .6f) * Fits(w, NameAt + Width(s, sc) + 30));
			// the arrow stands in the centre of the round end
			Crisp(() => Folder(fold[g], W + w - HeadC * U / 2, mid, (any ? 1 : .5f) * Fits(w, NameAt + 30)));
		}
		Flush();
		if (inside)
			Badge(W + IconAt + 18, mid - 11);
		if (!h)
			return;
		// the names are written on the tongues, a hint is needed only where they are not or where nothing happens
		if (!Roomy)
			HoverText = FargoGuide.T("Menu_" + groups[g]);
		if (!any)
			HoverText = FargoGuide.T("MenuLocked");
		else if (inside)
			HoverText = FargoGuide.T("HintInside");
		if (!any || !Clicked())
			return;
		unfolded = on ? -1 : g;
		SoundEngine.PlaySound(SoundID.MenuTick);
	}

	/// <param name="from">Upper edge of the window with the list.</param>
	private static void Row(int c, float y, float w, bool active, float from, float to)
	{
		var ch = GuideData.Chapters[c];
		bool cur = Card == 0 && c == Chapter, h = active && In(W - 4, Math.Max(y, from), w + 4, Math.Min(y + RowH, to) - Math.Max(y, from)) && !In(W + w - 16, from, 18, extra > 1 && unrolled > .5f ? to - from : 0);
		bool done = ch.ev < 2 && Progress.Done(ch) && ch.k != "start" && ch.k != "hm", ev = ch.ev == 1;
		string why = Hints.Why(c);
		// the tongue has the colour of its chapter, the one under the mouse and the open one are lighter
		var col = Color.Lerp(Tint(ch.k), new Color(255, 250, 238), cur ? .66f : h ? .46f : .26f);
		// events stand a little to the right under the boss that opens them
		float ox = ev ? 3 + 12 * unrolled : 0, x = ev ? W - 5 + 11 * unrolled : W - 22, end = W + w - (extra > 1 ? MathHelper.Lerp(2, 8, unrolled) : 2 + unrolled) * U, wide = end - x, tall = ItemC * U, mid = y + tall / 2;
		Crisp(() =>
		{
			Flap(ev ? "Pill" : "Tab", x, y, wide, tall, col, false);
		});
		Icon(c, W + IconAt - 1 + ox, mid, cur || h ? 25 : 23);
		if (Roomy && unrolled > 0)
		{
			float room = MenuWidth - 65 - ox - (done || why != null ? 24 : 0), big = ev ? .84f : .90f, s = Math.Min(big, big * room / Width(ch.Name, big));
			// what nobody has to do is written paler
			Text(ch.Name, W + NameAt + ox, mid - 10.4f * s, s, (cur ? Red : ev && RoadMap.Need(ch.k) == "free" ? Ink * .72f : Ink) * Fits(w, NameAt + ox + Width(ch.Name, s) + 18));
			if (done && unrolled > .9f)
			{
				Flush();
				Crisp(() => Medal("Done", end - 16, mid, Color.White));
			}
		}
		if (why != null)
			Badge(MathHelper.Lerp(W + IconAt + ox + 16, end - 16, unrolled), mid - 9 * (1 - unrolled));
		string need = ev ? RoadMap.Need(ch.k) : null;
		if (!h)
			return;
		HoverText = !Roomy ? ch.Name : need != null ? FargoGuide.T("NeedTip_" + need) : null;
		if (why != null)
			HoverText = (HoverText == null ? "" : HoverText + "\n") + FargoGuide.T(why);
		if (Clicked())
			Lead2(c);
	}
}
