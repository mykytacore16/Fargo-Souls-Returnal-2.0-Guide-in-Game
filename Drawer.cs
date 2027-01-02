using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>
/// The panel at the left: the contents and five packs, each of them unfolds its chapters, just like the lists of bosses at the right.
/// Only the contents and the packs are seen; under the mouse the whole panel slides out from under the book, shows the names and unfolds the pack that is being read.
/// </summary>
internal static partial class Book
{
	private static float drawer;
	private static float drawerLeft, drawerTop, drawerLow;
	/// <summary>How much of a tongue looks out of a closed drawer.</summary>
	private const float Shut = 46;

	private static readonly string[] packs = { "craft", "gear", "home", "money", "world" };
	/// <summary>Chapters of the handbook in each pack. The first one has the shelves of the workshop, the last one the creatures and the world.</summary>
	private static readonly string[][] packed = { new[] { "g_craft" }, new[] { "g_gear", "g_fight", "g_buffs", "g_arena", "g_abuse" }, new[] { "g_build", "g_home" }, new[] { "g_farm", "g_shop", "g_money" }, Array.Empty<string>() };
	private static List<int> handbook;
	/// <summary>The chapters of the handbook in the order of the drawer.</summary>
	internal static List<int> Handbook
	{
		get
		{
			if (handbook == null || handbook.Count != GuideData.Souls - GuideData.Handbook)
			{
				var all = Enumerable.Range(GuideData.Handbook, GuideData.Souls - GuideData.Handbook).ToList();
				handbook = packed.SelectMany(p => p).Select(k => all.FindIndex(i => GuideData.Chapters[i].k == k)).Where(i => i >= 0).Select(i => all[i]).ToList();
				handbook.AddRange(all.Except(handbook).ToList());
			}
			return handbook;
		}
	}

	/// <param name="C">Chapter, -2: the creatures, -3: the world.</param>
	/// <param name="Shelf">A shelf of the workshop.</param>
	/// <param name="Under">Stands below another line and is seen only when that one is unfolded.</param>
	private readonly record struct Leaflet(int C, string Shelf, string Name, string Sign, bool Under = false);
	private static List<Leaflet>[] leaflets;
	private static string leafletsFor;
	private static float leafletsWide, headS, leafS;

	private static void Sort()
	{
		string key = Terraria.Localization.Language.ActiveCulture.Name + "|" + Handbook.Count(Progress.Unlocked) + "|" + Classes.Length;
		if (leafletsFor == key)
			return;
		leafletsFor = key;
		leaflets = packed.Select(p => p.Select(k => GuideData.Chapters.FindIndex(c => c.k == k)).Where(i => i >= 0 && Progress.Unlocked(i)).Select(i => new Leaflet(i, null, Terraria.Localization.Language.Exists("Mods.FargoGuide.UI.Leaf_" + GuideData.Chapters[i].k) ? FargoGuide.T("Leaf_" + GuideData.Chapters[i].k) : GuideData.Chapters[i].Name, GuideData.Chapters[i].k)).ToList()).ToArray();
		int at = Crafting.Chapter;
		leaflets[0] = new();
		foreach (string s in Crafting.Shelves)
		{
			bool arm = Crafting.Class(s) != null;
			if (arm && leaflets[0].All(l => l.Shelf != Crafting.Arms))
				leaflets[0].Add(new Leaflet(at, Crafting.Arms, Crafting.Name(Crafting.Arms), Crafting.Sign(Crafting.Arms)));
			leaflets[0].Add(new Leaflet(at, s, Crafting.Name(s), Crafting.Sign(s), arm));
		}
		leaflets[^1].Add(new Leaflet(-2, null, FargoGuide.T("Creatures"), "creatures"));
		leaflets[^1].Add(new Leaflet(-3, null, FargoGuide.T("Lore"), "lore"));
		// room for the longest name and for the arrow behind it
		leafletsWide = Math.Max(Rows(LeafS), Packs(HeadS)) + 58;
	}
	private static float Rows(float s) => leaflets.SelectMany(l => l).Max(l => Width(l.Name, s) + (l.Under ? 14 : 0) + (l.Shelf == Crafting.Arms ? 20 : 0));
	private static float Packs(float s) => packs.Max(p => Width(FargoGuide.T("Pack_" + p), s)) + 30;

	private const float HeadS = .96f, LeafS = .90f;
	private static readonly float[] spread2 = new float[5];
	/// <summary>The unfolded pack, -1: none. And whether the classes below the weapons are seen.</summary>
	private static int pack = -1;
	private static bool armed;
	private static float armedOut, leafH, leafScroll, leafScrollTo, leafExtra;
	private static string packFor;

	/// <summary>How far down the drawer reached since the mouse came. When a pack is folded the panel gets shorter, but it must not run away from the mouse.</summary>
	private static float drawerHold;
	private static bool OverDrawer => In(drawerLeft - 6, drawerTop, 20 - drawerLeft, Math.Max(drawerLow, drawerHold) - drawerTop);

	/// <summary>The pack with the open page, -1 if it is a boss, an event or a soul.</summary>
	private static int PackOf() => Card < 0 || Card >= Wild.Lands && Card != global::FargoGuide.Lore.Settings ? packs.Length - 1 : Chapter < 0 ? -1 : Array.FindIndex(packed, p => p.Contains(GuideData.Chapters[Chapter].k));
	private static bool Reading(Leaflet l) => l.C switch
	{
		-2 => Card < 0 || Card >= Wild.Lands && !Lore.Is(Card),
		-3 => Lore.Is(Card) && Card != global::FargoGuide.Lore.Settings,
		_ => Card == 0 && Chapter == l.C && (l.C != Crafting.Chapter || l.Shelf == Class)
	};

	/// <summary>The wheel over the drawer moves its list and not the pages.</summary>
	private static bool DrawerWheel(int wheel)
	{
		if (!OverDrawer)
			return false;
		leafScrollTo = Math.Clamp(leafScrollTo - Math.Sign(wheel) * leafH * 2, 0, leafExtra);
		return true;
	}

	private static Color Cloth(int p) => p switch { 0 => new(246, 196, 128), 1 => new(238, 158, 166), 2 => new(178, 212, 146), 3 => new(244, 216, 122), _ => new(154, 194, 234) };

	private static void Drawer()
	{
		Sort();
		float u = U;
		string here = Chapter + "|" + Card + "|" + Class;
		if (packFor != here)
		{
			packFor = here;
			pack = PackOf();
			if (pack == 0 && Crafting.Class(Class) != null)
				armed = true;
			leafScrollTo = -1;
		}
		// what was unfolded only to have a look is folded again as soon as the drawer is shut
		if (drawer <= 0 && pack != PackOf())
			(pack, leafScrollTo) = (PackOf(), -1);
		if (opening < 1)
		{
			for (int p = 0; p < packs.Length; p++)
				spread2[p] = p == pack ? 1 : 0;
			armedOut = armed ? 1 : 0;
			leafH = 0;
		}

		bool Seen(Leaflet l) => !l.Under || armed;
		int lines = pack < 0 ? 0 : leaflets[pack].Count(Seen);
		// the rows get lower before the list begins to roll
		float room = MenuBottom + 6 - MenuTop - (packs.Length + 1) * HeadH - (2 * Round - Between) * u, row = (lines == 0 ? ItemC + Between : Math.Clamp((int)(room / u / lines), 11, ItemC + Between)) * u;
		if (leafH == 0)
			leafH = row;
		else
			Settled(ref leafH, row, .25f);
		Settled(ref armedOut, armed ? 1 : 0, .25f);
		if (lines * row > room)
			room = (int)(room / row) * row;
		leafExtra = Math.Max(0, lines * row - room);
		if (leafScrollTo < 0)
		{
			// the line that is being read has to be in sight
			int at = pack < 0 ? -1 : leaflets[pack].Where(Seen).ToList().FindIndex(Reading);
			leafScrollTo = at < 0 ? 0 : MathF.Round((at * row - room / 2 + row / 2) / row) * row;
		}
		leafScrollTo = Math.Clamp(leafScrollTo, 0, leafExtra);
		Settled(ref leafScroll, leafScrollTo, .25f);

		float free = home.X / K - Round * u - 8, wide = Math.Max(Shut, Math.Min(free, leafletsWide));
		// all names of one kind are written in letters of one size
		headS = HeadS * Math.Min(1, (wide - 58) / Packs(HeadS));
		leafS = LeafS * Math.Min(1, (wide - 58) / Rows(LeafS));
		bool roomy = wide > Shut + 30, over = opening >= 1 && OverDrawer && roomy;
		Settled(ref drawer, over ? 1 : 0, over ? .24f : .18f);
		float left = Lay(-Shut - (wide - Shut) * drawer, O.X), edge = left - Round * u;
		(drawerLeft, drawerTop) = (edge, Lay(MenuTop, O.Y));
		var tall = new float[packs.Length];
		for (int p = 0; p < packs.Length; p++)
		{
			Settled(ref spread2[p], p == pack ? 1 : 0, .22f);
			// a shut drawer shows nothing but the packs
			tall[p] = Math.Min(room, leaflets[p].Sum(Tall)) * spread2[p] * (roomy ? drawer : 1);
		}
		drawerLow = drawerTop + (packs.Length + 1) * HeadH + tall.Sum() + (2 * Round - Between) * u;
		drawerHold = over ? Math.Max(drawerHold, drawerLow) : 0;
		Crisp(() =>
		{
			Tongue("Back", edge - u, drawerTop + 2 * u, 24 - edge, drawerLow - drawerTop, Color.Black * .30f, true);
			Tongue("Back", edge, drawerTop, 24 - edge, drawerLow - drawerTop, Color.White, true);
		});

		float y = drawerTop + Round * u;
		bool first = Card == 0 && Chapter < 0;
		if (Flag(left, y, wide, "contents", FargoGuide.T("Contents"), new Color(240, 224, 192), first, false, -1, roomy))
			Lead2(-1);
		y += HeadH;
		for (int p = 0; p < packs.Length; p++)
		{
			float up = p == pack ? leafScroll : 0, top = y + HeadH;
			bool still = p == pack && spread2[p] > .9f && (drawer > .9f || !roomy);
			// a green sign inside that nobody can see now is shown on the pack itself
			float at2 = 0;
			bool inside = false;
			foreach (var l in leaflets[p])
			{
				inside |= Sign2(l) != null && !(still && at2 >= up - 1 && at2 + Tall(l) <= up + tall[p] + 1);
				at2 += Tall(l);
			}
			if (Flag(left, y, wide, "pack_" + packs[p], FargoGuide.T("Pack_" + packs[p]), Cloth(p), p == PackOf() && drawer < .5f, inside, p, roomy))
			{
				pack = p == pack ? -1 : p;
				leafScrollTo = -1;
				SoundEngine.PlaySound(SoundID.MenuTick);
			}
			y = top;
			if (tall[p] <= 0)
				continue;
			int pack2 = p;
			Window(edge, top, 24 - edge, tall[p], () =>
			{
				float at = top - up;
				foreach (var l in leaflets[pack2])
				{
					float h = Tall(l);
					if (h > 2 && at + h > top && at < top + tall[pack2])
						Leaf2(l, pack2, left, at, h, wide, still, top, top + tall[pack2], roomy);
					at += h;
				}
			});
			y += tall[p];
		}
		if (leafExtra > 1 && drawer > .9f && pack >= 0 && spread2[pack] > .9f)
			Groove(y - packs.Skip(pack + 1).Select((_, i) => HeadH + tall[pack + 1 + i]).Sum() - tall[pack], tall[pack]);
		Flush();
	}

	private static float Tall(Leaflet l) => l.Under ? leafH * armedOut : leafH;
	private static string Sign2(Leaflet l) => l.C >= 0 && l.Shelf == null ? Hints.Why(l.C) : null;

	private static void Settled(ref float v, float to, float part)
	{
		Glide(ref v, to, part);
		if (Math.Abs(v - to) < .004f * Math.Max(1, Math.Abs(to)))
			v = to;
	}

	/// <summary>A groove with a golden bead beside the book: there is more above or below.</summary>
	private static void Groove(float top, float tall)
	{
		float x = -7 * U, len = tall - 4, bead = Math.Max(30, len * tall / (tall + leafExtra)), at = top + 2 + (len - bead) * leafScroll / leafExtra;
		bool h = In(x - 3, top, 16, tall);
		if (h && Main.mouseLeft)
			leafScrollTo = Math.Clamp(MathF.Round(((Main.mouseY - O.Y) / K - top - bead / 2) / Math.Max(1, len - bead) * leafExtra / leafH) * leafH, 0, leafExtra);
		Crisp(() =>
		{
			Nine("Board", x, top + 2, 5 * U, len, new Color(120, 96, 88), 4);
			Nine("Bead", x, at, 5 * U, bead, h ? Color.White : new Color(236, 226, 214), 6);
		});
	}

	/// <summary>A wide tongue: the contents, or the name of a pack with an arrow behind it. True when it was clicked.</summary>
	private static bool Flag(float left, float y, float wide, string sign, string name, Color cloth, bool cur, bool inside, int p, bool roomy)
	{
		bool h = In(left - Round * U, y, 14 - left + Round * U, HeadH);
		float tall = HeadC * U, mid = y + tall / 2;
		var col = Color.Lerp(cloth, new Color(255, 250, 238), cur ? .66f : h ? .40f : 0);
		Crisp(() => Flap("TabLong", left, y, 22 - left, tall, col, false, true));
		Drawn(sign, left + 28, mid, h || cur ? 29 : 27, Color.White);
		if (drawer > .02f)
		{
			float show = Math.Clamp(drawer * 2.5f, 0, 1), s = headS;
			Text(name, left + 51, mid - 10.4f * s, s, (cur || h ? Red : Ink) * show);
			if (p >= 0)
				Crisp(() => Folder(spread2[p], -13, mid, show));
		}
		Flush();
		if (inside)
			Badge(left + 43, mid - 9);
		if (!h)
			return false;
		// a drawer without room for names tells them at the mouse
		if (!roomy)
			HoverText = name;
		if (inside)
			HoverText = (HoverText == null ? "" : HoverText + "\n") + FargoGuide.T("HintInside");
		return Clicked();
	}

	private static void Leaf2(Leaflet l, int p, float left, float y, float high, float wide, bool still, float from, float to, bool roomy)
	{
		bool fold = l.Shelf == Crafting.Arms, rolls = leafExtra > 1 && drawer > .5f, cur = !fold && Reading(l);
		float upper = Math.Max(y, from), lower = Math.Min(y + high, to);
		bool h = still && high > leafH * .8f && In(left - Round * U, upper, 14 - left + Round * U, lower - upper) && !(rolls && In(-10 * U, from, 12 * U, to - from));
		// rows are a little shorter than the tongue of their pack, the classes stand one step farther in
		float u = U, ox = l.Under ? 3 + 11 * drawer : 0, x = left + 3 * u + ox, tall = high - Between * u, mid = y + tall / 2, show = Math.Clamp(high / leafH * 2 - 1, 0, 1);
		var col = Color.Lerp(Cloth(p), new Color(255, 250, 238), cur ? .74f : h ? .56f : l.Under ? .44f : .32f);
		int cells = (int)MathF.Round(tall / u);
		Crisp(() => Flap(cells > 15 ? "Tab" : "Tab" + Math.Max(9, cells), x, y, 22 - x, tall, col, false, true));
		Drawn(l.Sign, left + 28 + ox, mid, Math.Min(h || cur ? 26 : 24, tall - 2), Color.White * show);
		string why = Sign2(l);
		if (drawer > .02f)
		{
			float ink = Math.Clamp(drawer * 2.5f, 0, 1) * show, s = Math.Min(Math.Min(leafS, tall / 23), leafS * (wide - 54 - ox - (why != null || fold ? 20 : 0) - (rolls ? 12 : 0)) / Width(l.Name, leafS));
			Text(l.Name, left + 51 + ox, mid - 10.4f * s - (cells < 14 ? 1 : 0), s, (cur || h ? Red : Ink) * ink);
			if (fold)
				Crisp(() => Folder(armedOut, rolls ? -26 : -13, mid, ink));
		}
		if (why != null)
			Badge(MathHelper.Lerp(left + 43, rolls ? -26 : -12, drawer), mid - 8 * (1 - drawer));
		if (!h)
			return;
		if (!roomy)
			HoverText = l.Name;
		if (why != null)
			HoverText = (HoverText == null ? "" : HoverText + "\n") + FargoGuide.T(why);
		if (!Clicked())
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		if (fold)
			armed = !armed;
		else if (l.C == -2)
			ShowCard(Wild.Index);
		else if (l.C == -3)
			ShowCard(Lore.Index);
		else if (l.C == Crafting.Chapter)
			OpenShelf(l.Shelf);
		else
			Lead2(l.C);
	}
}
