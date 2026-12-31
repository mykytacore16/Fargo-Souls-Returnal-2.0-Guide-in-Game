using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;

namespace FargoGuide;

/// <summary>A boss that the Soul of Eternity does not need may be passed by: the book then goes on to the next one. It can be taken back at any time.</summary>
internal static class Skips
{
	public static bool Allowed(string k) => k is not ("start" or "hm") && RoadMap.Need(k) is "good" or "free";
	public static bool Is(string k) => GuidePlayer.Local.Seen("skip:" + k);
	public static void Set(string k, bool on)
	{
		if (on)
			GuidePlayer.Local.Mark("skip:" + k);
		else
			GuidePlayer.Local.Unmark("skip:" + k);
		Hints.Forget();
		Book.Fresh();
		Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
	}
}

internal static partial class Book
{
	internal static bool Press(float x, float y, float w, float h) => In(x, y, w, h) && Clicked();
	/// <summary>A click leads to the ways of the other mods, they stand right after the main one.</summary>
	internal static void LeadWays(string text)
	{
		HoverText = text + "\n" + FargoGuide.T("OpenPage");
		if (Clicked())
			Go(-1, 1, 1);
	}
	internal static void Whisper(string text) => HoverText = text;
	/// <summary>Something was decided on the page, it has to be written anew.</summary>
	internal static void Fresh() => built = null;
}

/// <summary>On the first pages of an optional boss: he may be skipped, and the book shows what to do next.</summary>
internal class SkipNote : Block
{
	private readonly string k, button;
	private readonly List<string> text;
	private readonly bool done;
	private const float S = .86f, BS = .84f;
	public SkipNote(string k, float w)
	{
		this.k = k;
		W = w;
		done = Skips.Is(k);
		text = Fit(FargoGuide.T(done ? "SkipDone" : "SkipText"), w, S);
		button = FargoGuide.T(done ? "SkipBack" : "SkipDo");
		H = text.Count * 19.6f + 38;
	}
	public override void Draw(float x, float y)
	{
		Text(text, x, y, S, 19.6f, Book.Ink);
		y += text.Count * 19.6f + 4;
		float bw = Book.Width(button, BS) + 22;
		bool on = Book.In(x, y, bw, 28);
		Book.Blot(x - 4, y - 3, bw + 8, 34, k.Length, on ? .5f : .3f);
		Book.Frame(x, y, bw, 27, on ? Book.Red : Book.Accent, on ? 2f : 1.5f, k.Length + 3);
		Book.Text(button, x + 11, y + 3, BS, on ? Book.Red : Book.Accent);
		if (!Book.Press(x, y, bw, 28))
			return;
		Skips.Set(k, !done);
		if (!done)
			Book.Go(Progress.Next());
	}
}

/// <summary>Bosses of one tier go as one pack: all of them are needed, in any order.</summary>
internal class Pack : Block
{
	private readonly List<(int c, List<string> name)> l;
	private readonly List<string> text;
	private readonly bool order;
	private readonly string own;
	private const float S = .86f, NS = .74f;
	public Pack(string k, float w)
	{
		(W, own) = (w, k);
		order = k is "twins" or "destroyer" or "prime";
		text = Fit(FargoGuide.T(order ? "PackMech" : "PackLate"), w, S);
		l = Progress.Tier(k).Select(q => GuideData.Chapters.FindIndex(c => c.k == q)).Select(c => (c, Fit(GuideData.Chapters[c].Name, w / 3 - 8, NS))).ToList();
		H = text.Count * 19.6f + 60 + l.Max(q => q.name.Count) * 16.5f;
	}
	public override void Draw(float x, float y)
	{
		Text(text, x, y, S, 19.6f, Book.Ink);
		y += text.Count * 19.6f + 6;
		float cell = W / 3;
		for (int i = 0; i < l.Count; i++)
		{
			var (c, name) = l[i];
			var ch = GuideData.Chapters[c];
			float cx = x + cell * (i + .5f);
			bool on = Book.In(cx - cell / 2 + 3, y - 2, cell - 6, 46 + name.Count * 16.5f), done = Progress.Done(ch);
			if (ch.k == own || on)
				Book.Ring(cx - 26, y - 4, 52, 50, on ? Book.Red : Book.Accent, 1.8f, i, 1.12f);
			Book.Icon(c, cx, y + 21, 40);
			if (done)
				Book.Over(() => Book.Medal("Done", cx + 16, y + 35, Color.White));
			for (int n = 0; n < name.Count; n++)
				Book.Text(name[n], cx - Book.Width(name[n], NS) / 2, y + 47 + n * 16.5f, NS, on ? Book.Red : Book.Ink);
			if (order && i + 1 < l.Count)
				Book.Arrow(cx + 30, y + 21, cx + cell - 30, y + 21, .12f, Book.Faded, 1.8f, i);
			if (on)
				Book.LeadTo(c, ch.Name);
		}
	}
}
