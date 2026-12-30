using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>A board under a long chapter with the names of all its sections: a click opens the section at once, the one that is being read stands in a golden frame.</summary>
internal static partial class Book
{
	/// <param name="Name">The whole heading.</param>
	/// <param name="Short">What stands on the plate: "Hell: a bridge with a room" is simply "Hell" there.</param>
	private readonly record struct Section(string Name, string Short, int Spread);

	private static List<Page> sectionsOf;
	private static readonly List<Section> sections = new();
	private static readonly List<(int n, float x, int row, float w)> plates = new();
	private static float plateH, plateS;
	private const float BarX = 34, BarW = W - 68, BarTop = 598, PlateTop = 628, PlateGap = 4;

	/// <summary>Lower edge of the board, the edge of the book when there is none.</summary>
	private static float BarBottom => plates.Count == 0 ? H : PlateTop + (plates[^1].row + 1) * (plateH + PlateGap) + 6;

	/// <summary>Looks once through the pages of the chapter for its headings and divides their names into rows.</summary>
	private static void Survey()
	{
		if (sectionsOf == pages)
			return;
		sectionsOf = pages;
		sections.Clear();
		plates.Clear();
		// a few pages are leafed through faster than any list is read
		if (Spreads < 4)
			return;
		for (int p = 0; p < pages.Count; p++)
			foreach (var (b, x, y) in pages[p].Blocks.Where(q => q.b is Titled { Section: not null }).OrderBy(q => q.y).ThenBy(q => q.x))
			{
				string name = ((Titled)b).Section;
				if (sections.All(s => s.Name != name))
					sections.Add(new(name, name, p / 2));
			}
		if (sections.Count < 3)
		{
			sections.Clear();
			return;
		}
		for (int i = 0; i < sections.Count; i++)
		{
			var s = sections[i];
			string brief = s.Name.Split(": ")[0];
			// two sections about the same place keep their whole names
			if (brief.Length > 3 && sections.Count(q => q.Name.Split(": ")[0] == brief) == 1)
				sections[i] = s with { Short = char.ToUpper(brief[0]) + brief[1..] };
		}
		// on a low screen the plates get smaller, so that the last row is still seen
		float room = (Main.screenHeight - O.Y) / K - PlateTop - 10;
		foreach (var (scale, high) in new[] { (.82f, 29f), (.74f, 26f), (.66f, 23f) })
		{
			(plateS, plateH) = (scale, high);
			if (Rows() * (high + PlateGap) <= room)
				return;
		}
	}

	private static int Rows()
	{
		plates.Clear();
		const float x0 = BarX + 12, wide = BarW - 24;
		var widths = sections.Select(s => Math.Min(wide, Width(s.Short, plateS) + 22)).ToList();
		// as few rows as possible, all of them about equally full
		int rows = 1, row = 0;
		List<List<int>> cut;
		for (; ; rows++)
		{
			float goal = widths.Sum(w => w + PlateGap) / rows;
			cut = new() { new() };
			float at = 0;
			for (int i = 0; i < widths.Count; i++)
			{
				float w = widths[i] + PlateGap;
				if (cut[^1].Count > 0 && (at + w > wide + PlateGap || cut.Count < rows && at + w / 2 > goal))
				{
					cut.Add(new());
					at = 0;
				}
				cut[^1].Add(i);
				at += w;
			}
			if (cut.Count <= rows)
				break;
		}
		foreach (var l in cut)
		{
			// the rest of the row is shared out, so both ends are straight
			float more = (wide - l.Sum(i => widths[i]) - (l.Count - 1) * PlateGap) / l.Count, x = x0;
			foreach (int i in l)
			{
				plates.Add((i, x, row, widths[i] + more));
				x += widths[i] + more + PlateGap;
			}
			row++;
		}
		return row;
	}

	/// <summary>Drawn before the book, the upper edge of the board lies under the cover.</summary>
	private static void Bar()
	{
		Survey();
		if (plates.Count == 0)
			return;
		// what begins on this spread is being read, otherwise the last section that began before it
		int now = sections.FindLastIndex(s => s.Spread < Spread);
		bool Here(int i) => sections[i].Spread == Spread || i == now && sections.All(s => s.Spread != Spread);
		int over = -1;
		foreach (var (n, x, row, w) in plates)
			if (In(x, PlateTop + row * (plateH + PlateGap), w, plateH))
				over = n;
		Crisp(() =>
		{
			Nine("Board", BarX + 3, BarTop + 4, BarW, BarBottom - BarTop, Color.Black * .30f);
			Nine("Board", BarX, BarTop, BarW, BarBottom - BarTop, Color.White);
			foreach (var (n, x, row, w) in plates)
			{
				float y = PlateTop + row * (plateH + PlateGap);
				bool here = Here(n);
				Nine("Row", x, y, w, plateH, here ? new Color(255, 246, 220) : n == over ? new Color(250, 232, 200) : new Color(226, 200, 166), 8);
				if (here || n == over)
					Nine("Frame", x, y, w, plateH, here ? Color.White : Color.White * .55f, 8);
			}
		});
		foreach (var (n, x, row, w) in plates)
			Text(sections[n].Short, x + (w - Width(sections[n].Short, plateS)) / 2, PlateTop + row * (plateH + PlateGap) + plateH / 2 - 9.8f * plateS, plateS, Here(n) || n == over ? Red : Ink);
		if (over < 0)
			return;
		// the whole heading only where the plate shows a part of it, or it would cover the plates around
		if (sections[over].Short != sections[over].Name)
			HoverText = sections[over].Name;
		if (!Clicked() || sections[over].Spread == Spread)
			return;
		SoundEngine.PlaySound(SoundID.MenuTick);
		int to = sections[over].Spread;
		Flip(to > Spread ? 1 : -1, Math.Abs(to - Spread) > 1 ? 3 : 1);
		queue = 0;
		Spread = to;
	}
}
