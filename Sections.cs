using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>A ribbon of tongues under a long chapter, one for each of its sections: a click opens the section at once. The ribbon is leafed through with the wheel or with the arrows. Where it goes on, its end slips under the leather: the golden line of the cover bends up there just as it does at the corner.</summary>
internal static partial class Book
{
	/// <param name="Name">The whole heading.</param>
	/// <param name="Short">What stands on the tongue: "Hell: a bridge with a room" is simply "Hell" there.</param>
	private readonly record struct Section(string Name, string Short, int Spread);

	private static List<Page> sectionsOf;
	private static readonly List<Section> sections = new();
	/// <summary>Where each tongue begins in the row and how wide it is.</summary>
	private static readonly List<(float x, float w)> flaps = new();
	private const float BarX = 50, BarW = W - 100, BarTop = 586;
	/// <summary>From the bend at the corner of the cover to the same bend beside the ribbon, in dots, and how much of the ribbon is covered.</summary>
	private const int Pocket = 28;
	private static float Cover => (Pocket - 1) * U;
	/// <summary>Where the first whole tongue begins beside the left pocket. Counted for the open book, not for one that is still growing.</summary>
	private static float Free => (Pocket - 1 + Between) * Math.Max(1, MathF.Round(2 * Rest * Main.UIScale)) / (Rest * Main.UIScale);
	/// <summary>Lower ends of the tongues, and of the flap below them: around the tongues lies as much leather as in the list of bosses.</summary>
	private static float BarLow => Lay(610, O.Y) + 18 * U;
	private static float BarEnd => BarLow + Round * U;
	private static float barLong, bar, barTo, barS;
	/// <summary>Where an arrow was clicked last. When its pocket goes away, the next quick click there must not open the tongue below it.</summary>
	private static Vector2 leafed;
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
		// a little smaller letters are better than a ribbon that is too long by one tongue
		barS = Lengths(.82f, 34) <= BarW ? .82f : Enumerable.Range(75, 7).Select(q => q / 100f).LastOrDefault(q => Lengths(q, 30) <= BarW, .82f);
		barLong = Lengths(barS, barS < .82f ? 30 : 34);
		// a short row fills the whole width of the book
		if (barLong < BarW)
		{
			float more = (BarW - barLong) / flaps.Count;
			for (int i = 0; i < flaps.Count; i++)
				flaps[i] = (flaps[i].x + i * more, flaps[i].w + more);
			barLong = BarW;
		}
		else if (flaps.FindIndex(f => f.x - Free >= barLong - BarW) is var j and > 0)
		{
			// the last tongues are a little wider, so that at the end of the ribbon only whole ones are seen
			int n = flaps.Count - j;
			float more = (flaps[j].x - Free + BarW - barLong) / n;
			for (int i = 0; i < n; i++)
				flaps[j + i] = (flaps[j + i].x + i * more, flaps[j + i].w + more);
			barLong += n * more;
		}
		bar = barTo = 0;
	}

	private static float Lengths(float size, float edges)
	{
		flaps.Clear();
		float at = 0;
		foreach (var s in sections)
		{
			float w = Width(s.Short, size) + edges;
			flaps.Add((at, w));
			at += w + 3;
		}
		return at - 3;
	}

	private static float BarMore => Math.Max(0, barLong - BarW);
	private static bool BarScrolls => barLong > BarW + 1;
	private static bool OverBar => flaps.Count > 0 && In(BarX - 12, H - 14, BarW + 24, BarEnd - H + 14);

	/// <summary>The wheel over the row moves the row and not the pages.</summary>
	private static bool BarWheel(int wheel)
	{
		if (!OverBar)
			return false;
		if (BarScrolls)
			Leaf(-Math.Sign(wheel), 1);
		return true;
	}

	/// <summary>The ribbon always stops where a tongue begins right beside the left pocket, so only its right end goes under the leather.</summary>
	private static void Stop(float at)
	{
		float free = Free;
		if (at <= free / 2)
			barTo = 0;
		else if (at >= BarMore - free / 2)
			barTo = BarMore;
		else
			barTo = Math.Clamp(flaps.Select(f => f.x - free).MinBy(x => Math.Abs(x - at)), 0, BarMore);
	}

	/// <summary>Moves the ribbon by some tongues.</summary>
	private static void Leaf(int way, int count)
	{
		float was = barTo, free = Free;
		// the first tongue that is seen whole
		int first = barTo <= 0 ? 0 : flaps.FindIndex(f => f.x - barTo >= free - 2), to = Math.Clamp((first < 0 ? flaps.Count - 1 : first) + way * count, 0, flaps.Count - 1);
		barTo = to == 0 ? 0 : Math.Clamp(flaps[to].x - free, 0, BarMore);
		// at the very start the first tongues stand without a pocket, one step has to be seen
		if (barTo == was && way > 0)
			barTo = BarMore;
		if (barTo != was)
			SoundEngine.PlaySound(SoundID.MenuTick);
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
			Stop(BarScrolls ? flaps[first].x + flaps[first].w / 2 - BarW / 2 : 0);
		}
		Glide(ref bar, barTo, .22f);
		float u = U, low = BarLow, mid = (610 + low) / 2, x0 = BarX;
		// how far each pocket hangs out: it comes as soon as the ribbon goes on at its side
		float Out(int e) => BarScrolls ? Math.Clamp((e == 0 ? bar : BarMore - bar) / 26, 0, 1) : 0;
		float from = x0 + (Out(0) > .5f ? Cover : 0), till = x0 + BarW - (Out(1) > .5f ? Cover : 0);
		int over = -1;
		if (leafed != default && Vector2.Distance(leafed, Main.MouseScreen) > 14)
			leafed = default;
		if (leafed == default && In(from, H - 10, till - from, low - H + 12))
			over = flaps.FindIndex(f => In(x0 + f.x - bar, H - 10, f.w, low - H + 12));
		var tint = Color.Lerp(Paint, new Color(236, 212, 184), .55f);
		// the same flap of the cover as at the right side, only it hangs down
		Crisp(() =>
		{
			Tongue("BackDown", BarX - (Round - 1) * u, BarTop, BarW + 2 * Round * u, BarEnd - BarTop + 2 * u, Color.Black * .30f);
			Tongue("BackDown", BarX - Round * u, BarTop, BarW + 2 * Round * u, BarEnd - BarTop, Color.White);
		});
		// the bends stand on whole dots; closed they lie exactly on the corners of the cover
		float Bend(int e) => MathF.Round(Out(e) * Pocket) * u;
		float cutL = Bend(0) > 0 ? Bend(0) - 4 * u : -2 * u, cutR = Bend(1) > 0 ? Bend(1) - 4 * u : -2 * u;
		Window(x0 + cutL, BarTop, BarW - cutL - cutR, 90, () =>
		{
			Crisp(() =>
			{
				// the open one hangs a little lower and is drawn last
				for (int turn = 0; turn < 2; turn++)
					for (int i = 0; i < flaps.Count; i++)
					{
						bool here = Here(i);
						float x = x0 + flaps[i].x - bar;
						if (here != (turn == 1) || x > x0 + BarW || x + flaps[i].w < x0)
							continue;
						Flap("TabDown", x, BarTop, flaps[i].w, low - BarTop + (here ? 2 * u : i == over ? u : 0), Color.Lerp(tint, new Color(255, 250, 238), here ? .62f : i == over ? .46f : .10f), here);
					}
			});
			for (int i = 0; i < flaps.Count; i++)
				Text(sections[i].Short, x0 + flaps[i].x - bar + (flaps[i].w - Width(sections[i].Short, barS)) / 2, mid - 11 * barS + (Here(i) ? u : i == over ? u / 2 : 0), barS, Here(i) || i == over ? Red : Ink);
		});
		if (BarScrolls)
		{
			// on the golden line a bead shows which part of the ribbon is seen
			float track = BarW - 2 * (Cover + 10 * u), part = Math.Max(24, track * BarW / barLong), at = x0 + Cover + 10 * u + (track - part) * bar / BarMore, line = Lay(BarEnd, O.Y) - 4 * u;
			Crisp(() =>
			{
				Strip(at, line - u, part, 3 * u, new Color(94, 20, 62));
				Strip(at + u, line, part - 2 * u, u, new Color(255, 236, 150));
			});
			for (int e = 0; e < 2; e++)
			{
				float open = Bend(e), wide = (Pocket + 5) * u, x = e == 0 ? x0 - Round * u : x0 + BarW + Round * u - wide;
				if (open <= 0)
					continue;
				bool on = Out(e) > .5f && In(x, H - 10, wide, BarEnd - H + 12);
				Glide(ref ends[e], on ? 1 : 0, .25f);
				float edge = e == 0 ? x0 - Round * u + open : x0 + BarW + Round * u - open, centre = e == 0 ? edge + 3.5f * u - open / 2 : edge - 3.5f * u + open / 2;
				Crisp(() =>
				{
					Corner("Bend", edge, BarEnd, e == 0);
					Piece(on ? "TurnOn" : "Turn", centre + (e == 0 ? -1 : 1) * u * ends[e], mid + 1.5f * u, Color.White * Math.Clamp(Out(e) * 3 - 2, 0, 1), e == 0);
				});
				if (on && Clicked())
				{
					Leaf(e == 0 ? -1 : 1, 3);
					leafed = Main.MouseScreen;
				}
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
