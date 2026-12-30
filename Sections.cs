using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>A row of tongues under a long chapter, one for each of its sections: a click opens the section at once. The row is leafed through with the wheel or with the arrows at its ends.</summary>
internal static partial class Book
{
	/// <param name="Name">The whole heading.</param>
	/// <param name="Short">What stands on the tongue: "Hell: a bridge with a room" is simply "Hell" there.</param>
	private readonly record struct Section(string Name, string Short, int Spread);

	private static List<Page> sectionsOf;
	private static readonly List<Section> sections = new();
	/// <summary>Where each tongue begins in the row and how wide it is.</summary>
	private static readonly List<(float x, float w)> flaps = new();
	private const float BarX = 50, BarW = W - 100, BarTop = 586, BarS = .82f, End = 32;
	/// <summary>Lower ends of the tongues, and of the flap below them: around the tongues lies as much leather as in the list of bosses.</summary>
	private static float BarLow => Lay(610, O.Y) + 18 * U;
	private static float BarEnd => BarLow + Round * U;
	private static float barLong, bar, barTo;
	private static int barAt = -1;
	private static readonly float[] ends = new float[2];

	/// <summary>Looks once through the pages of the chapter for its headings.</summary>
	private static void Survey()
	{
		if (sectionsOf == pages)
			return;
		sectionsOf = pages;
		sections.Clear();
		flaps.Clear();
		barAt = -1;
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
		float at = 0;
		foreach (var s in sections)
		{
			float w = Width(s.Short, BarS) + 34;
			flaps.Add((at, w));
			at += w + 3;
		}
		barLong = at - 3;
		// a short row fills the whole width of the book
		if (barLong < BarW)
		{
			float more = (BarW - barLong) / flaps.Count;
			for (int i = 0; i < flaps.Count; i++)
				flaps[i] = (flaps[i].x + i * more, flaps[i].w + more);
			barLong = BarW;
		}
		bar = barTo = 0;
	}

	private static float BarMore => Math.Max(0, barLong - (BarW - 2 * End));
	private static bool BarScrolls => barLong > BarW + 1;
	private static bool OverBar => flaps.Count > 0 && In(BarX - 12, H - 14, BarW + 24, BarEnd - H + 14);

	/// <summary>The wheel over the row moves the row and not the pages.</summary>
	private static bool BarWheel(int wheel)
	{
		if (!OverBar)
			return false;
		if (BarScrolls)
			barTo = Math.Clamp(barTo - Math.Sign(wheel) * 190, 0, BarMore);
		return true;
	}

	/// <summary>Drawn before the book, the upper ends of the tongues lie under the cover.</summary>
	private static void Bar()
	{
		Survey();
		if (flaps.Count == 0)
			return;
		// what begins on this spread is being read, otherwise the last section that began before it
		int last = sections.FindLastIndex(s => s.Spread < Spread);
		bool none = sections.All(s => s.Spread != Spread);
		bool Here(int i) => sections[i].Spread == Spread || i == last && none;
		if (barAt != Spread)
		{
			// the row follows the reader
			barAt = Spread;
			int first = Enumerable.Range(0, sections.Count).FirstOrDefault(Here);
			barTo = Math.Clamp(flaps[first].x + flaps[first].w / 2 - (BarW - 2 * End) / 2, 0, BarScrolls ? BarMore : 0);
		}
		Glide(ref bar, barTo, .22f);
		float side = BarScrolls ? End : 0, x0 = BarX + side, wide = BarW - 2 * side;
		int over = -1;
		if (In(x0, H - 10, wide, BarLow - H + 12))
			over = flaps.FindIndex(f => In(x0 + f.x - bar, H - 10, f.w, BarLow - H + 12));
		var tint = Color.Lerp(Paint, new Color(236, 212, 184), .55f);
		float u = U, low = BarLow, mid = (610 + low) / 2;
		// the same flap of the cover as at the right side, only it hangs down
		Crisp(() =>
		{
			Tongue("BackDown", BarX - (Round - 1) * u, BarTop, BarW + 2 * Round * u, BarEnd - BarTop + 2 * u, Color.Black * .30f);
			Tongue("BackDown", BarX - Round * u, BarTop, BarW + 2 * Round * u, BarEnd - BarTop, Color.White);
		});
		Window(x0 - (BarScrolls ? 0 : 6), BarTop, wide + (BarScrolls ? 0 : 12), 90, () =>
		{
			Crisp(() =>
			{
				// the open one hangs a little lower and is drawn last
				for (int turn = 0; turn < 2; turn++)
					for (int i = 0; i < flaps.Count; i++)
					{
						bool here = Here(i);
						float x = x0 + flaps[i].x - bar;
						if (here != (turn == 1) || x > x0 + wide || x + flaps[i].w < x0)
							continue;
						Flap("TabDown", x, BarTop, flaps[i].w, low - BarTop + (here ? 2 * u : i == over ? u : 0), Color.Lerp(tint, new Color(255, 250, 238), here ? .62f : i == over ? .46f : .10f), here);
					}
			});
			for (int i = 0; i < flaps.Count; i++)
				Text(sections[i].Short, x0 + flaps[i].x - bar + (flaps[i].w - Width(sections[i].Short, BarS)) / 2, mid - 11 * BarS + (Here(i) ? u : i == over ? u / 2 : 0), BarS, Here(i) || i == over ? Red : Ink);
		});
		if (BarScrolls)
			for (int e = 0; e < 2; e++)
			{
				bool can = e == 0 ? barTo > 1 : barTo < BarMore - 1, on = can && In(e == 0 ? BarX - 4 : BarX + BarW - End + 4, H - 10, End, BarLow - H + 12);
				Glide(ref ends[e], on ? 1 : 0, .25f);
				float cx = e == 0 ? BarX + End / 2 - 4 : BarX + BarW - End / 2 + 4;
				// where nothing more follows the arrow is only a pale mark
					Crisp(() => Piece(on ? "TurnOn" : "Turn", cx + (e == 0 ? -3 : 3) * ends[e], mid, Color.White * (can ? 1 : .35f), e == 0));
				if (on && Clicked())
				{
					SoundEngine.PlaySound(SoundID.MenuTick);
					barTo = Math.Clamp(barTo + (e == 0 ? -1 : 1) * wide * .7f, 0, BarMore);
				}
			}
		if (over < 0)
			return;
		// the whole heading only where the tongue shows a part of it, or it would cover its neighbours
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
