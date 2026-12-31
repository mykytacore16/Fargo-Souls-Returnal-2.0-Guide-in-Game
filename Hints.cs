using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace FargoGuide;

/// <summary>Tells in the chat that there is something new to read: a boss or an event has come into reach, or Hardmode has begun.</summary>
internal static class Herald
{
	private static HashSet<int> reached;
	private static bool hard;
	private static int quiet;

	/// <summary>What is open when the world is entered is not news. A server tells about its bosses a little later, so the first seconds are silent.</summary>
	public static void Forget() => (reached, quiet) = (null, 10);

	/// <summary>Once in a second.</summary>
	public static void Look()
	{
		var l = GuideData.Chapters;
		if (l.Count == 0)
			return;
		var now = Enumerable.Range(0, GuideData.Handbook).Where(c => Progress.Reached(c) && (c < GuideData.Bosses || Progress.Timely(c))).ToHashSet();
		var (before, soft) = (reached, !hard);
		(reached, hard) = (now, Main.hardMode);
		if (before == null || quiet > 0)
		{
			quiet--;
			return;
		}
		var fresh = now.Where(c => !before.Contains(c) && !Progress.Done(l[c]) && !GuidePlayer.Local.Seen("open:" + l[c].k) && !(l[c].k is "eater" or "brain" && l[c].k == "brain" != WorldGen.crimson)).Select(c => l[c].Name).ToList();
		bool turned = soft && hard;
		if (fresh.Count == 0 && !turned || fresh.Count > 0 && GuideConfig.Instance.ShowAllChapters && !turned)
			return;
		Hints.Forget();
		const int most = 3;
		string text = fresh.Count == 0 ? null : string.Join(", ", fresh.Take(most)), say = $"[i:{ItemID.Book}] ";
		if (fresh.Count > most)
			text = FargoGuide.T("NewMore", text, fresh.Count - most);
		if (turned)
			say += FargoGuide.T("NewHard") + (text == null ? "" : " ");
		if (text != null)
			say += FargoGuide.T(turned ? "NewAlso" : "NewChapter", text);
		if (FargoGuide.Toggle?.GetAssignedKeys().FirstOrDefault() is { Length: > 0 } key)
			say += " " + FargoGuide.T("NewKey", key);
		Main.NewText(say, new Color(255, 170, 205));
	}
}

/// <summary>What nobody has read yet and what is worth reading now: the next boss, an event the souls need, the parts of the handbook. Only a few at a time, the next ones come when these are read.</summary>
internal static class Hints
{
	private const int Most = 3;
	/// <summary>The handbook in the order in which a new player needs it.</summary>
	private static readonly string[] books = { "g_gear", "g_craft", "g_arena", "g_buffs", "g_home", "g_build", "g_farm", "g_shop", "g_fight", "g_money" };
	/// <summary>These have other advice for Hardmode, so they are worth a second look.</summary>
	private static readonly string[] twice = { "g_gear", "g_craft", "g_arena", "g_buffs", "g_farm", "g_shop", "g_fight", "g_money" };

	private static readonly Dictionary<int, string> now = new();
	private static uint counted;
	private static string counterFor;

	/// <summary>Why this chapter should be read, or null.</summary>
	public static string Why(int chapter) => Now().GetValueOrDefault(chapter);
	/// <summary>A boss or an event waits, or Hardmode has begun: worth a sign outside the book too.</summary>
	public static bool Urgent => Now().Values.Any(w => w != "HintBook");

	public static void Forget() => counterFor = null;

	private static Dictionary<int, string> Now()
	{
		string who = GuidePlayer.Key(Main.LocalPlayer.name);
		if (who == counterFor && Main.GameUpdateCount - counted < 30)
			return now;
		(counterFor, counted) = (who, Main.GameUpdateCount);
		now.Clear();
		var l = GuideData.Chapters;
		var me = GuidePlayer.Local;
		void Add(int c, string why)
		{
			if (c >= 0 && now.Count < Most)
				now.TryAdd(c, why);
		}
		int next = Book.CurrentChapter();
		if (next >= 0 && !me.Seen("open:" + l[next].k))
			Add(next, l[next].k is "start" or "hm" ? "HintBook" : "HintBoss");
		int ev = Enumerable.Range(GuideData.Bosses, GuideData.Handbook - GuideData.Bosses).OrderBy(c => RoadMap.Need(l[c].k) == "must" ? 0 : 1).FirstOrDefault(c => Progress.Reached(c) && !Progress.Done(l[c]) && Progress.Timely(c) && RoadMap.Need(l[c].k) is "must" or "soul" && !me.Seen("open:" + l[c].k), -1);
		Add(ev, "HintEvent");
		foreach (string k in books)
		{
			int c = l.FindIndex(q => q.k == k);
			if (c >= 0 && !me.Seen("open:" + k))
				Add(c, "HintBook");
			else if (c >= 0 && Main.hardMode && twice.Contains(k) && !me.Seen("hard:" + k))
				Add(c, "HintHard");
		}
		return now;
	}

	/// <summary>Who has read these chapters in Hardmode before the signs existed is not sent there again.</summary>
	public static void Settle(GuidePlayer me)
	{
		if (me.Seen("hints"))
			return;
		me.Mark("hints");
		if (Main.hardMode)
			foreach (string k in twice)
				if (me.Seen("open:" + k))
					me.Mark("hard:" + k);
	}
}
