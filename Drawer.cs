using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace FargoGuide;

/// <summary>The panel at the left: the contents, the handbook, the creatures and the world. Only the pictures are seen; under the mouse the whole panel slides out from under the book and shows the names.</summary>
internal static partial class Book
{
	private static float drawer;
	private static float drawerLeft, drawerTop, drawerLow;
	/// <summary>How much of a tongue looks out of a closed drawer.</summary>
	private const float Shut = 46;

	private static bool OverDrawer => In(drawerLeft - 6, drawerTop, 20 - drawerLeft, drawerLow - drawerTop);

	private static void Drawer()
	{
		var rows = new List<(int c, string name, bool cur)> { (-1, FargoGuide.T("Contents"), Card == 0 && Chapter < 0) };
		for (int i = GuideData.Handbook; i < GuideData.Souls; i++)
			if (Progress.Unlocked(i))
				rows.Add((i, GuideData.Chapters[i].Name, Card == 0 && Chapter == i));
		rows.Add((-2, FargoGuide.T("Creatures"), Card < 0 || Card >= Wild.Lands && !Lore.Is(Card)));
		rows.Add((-3, FargoGuide.T("Lore"), Lore.Is(Card) && Card != global::FargoGuide.Lore.Settings));

		float u = U, size = .90f;
		// the rows are as high as there is room for all of them
		int cells = Math.Clamp((int)(((MenuBottom - MenuTop) / u - 2 * Round + Between) / rows.Count) - Between, 9, HeadC);
		float step = (cells + Between) * u, tall = cells * u, room = home.X / K - Round * u - 8;
		float wide = Math.Max(Shut, Math.Min(room, 52 + rows.Max(r => Width(r.name, size)) + 6));
		bool over = opening >= 1 && OverDrawer && wide > Shut + 30;
		Glide(ref drawer, over ? 1 : 0, over ? .24f : .18f);
		if (drawer < .004f) drawer = 0;
		if (drawer > .996f) drawer = 1;
		float left = Lay(-Shut - (wide - Shut) * drawer, O.X), edge = left - Round * u;
		(drawerLeft, drawerTop) = (edge, Lay(MenuTop, O.Y));
		drawerLow = drawerTop + rows.Count * step + (2 * Round - Between) * u;
		Crisp(() =>
		{
			Tongue("Back", edge - u, drawerTop + 2 * u, 24 - edge, drawerLow - drawerTop, Color.Black * .30f, true);
			Tongue("Back", edge, drawerTop, 24 - edge, drawerLow - drawerTop, Color.White, true);
		});
		float y = drawerTop + Round * u;
		foreach (var (c, name, cur) in rows)
		{
			bool h = In(edge, y - u, 14 - edge, step);
			var col = c == -3 ? new Color(150, 190, 232) : c == -2 ? new Color(168, 210, 134) : c < 0 ? new Color(240, 224, 192) : Color.Lerp(Tint(GuideData.Chapters[c].k), new Color(255, 236, 226), .22f);
			col = Color.Lerp(col, new Color(255, 250, 238), cur ? .66f : h ? .40f : 0);
			string why = c >= 0 ? Hints.Why(c) : null;
			float at = y;
			Crisp(() =>
			{
				Flap("Tab", left, at, 22 - left, tall, col, false, true);
			});
			Icon(c, left + 28, y + tall / 2, Math.Min(h || cur ? 28 : 26, tall - 8));
			if (drawer > .02f)
			{
				float s = Math.Min(size, size * (wide - 58 - (why != null ? 20 : 0)) / Width(name, size));
				Text(name, left + 51, y + tall / 2 - 10.4f * s, s, (cur || h ? Red : Ink) * Math.Clamp(drawer * 2.5f, 0, 1));
			}
			if (why != null)
				Badge(MathHelper.Lerp(left + 45, -4, drawer), y + tall / 2 - 9 * (1 - drawer));
			y += step;
			if (!h)
				continue;
			// a drawer without room for names tells them at the mouse
			if (wide <= Shut + 30)
				HoverText = name;
			if (why != null)
				HoverText = (HoverText == null ? "" : HoverText + "\n") + FargoGuide.T(why);
			if (!Clicked())
				continue;
			if (c == -2)
				ShowCard(Wild.Index);
			else if (c == -3)
				ShowCard(Lore.Index);
			else
				Lead2(c);
		}
		Flush();
	}
}
