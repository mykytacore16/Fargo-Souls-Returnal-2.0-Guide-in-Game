using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>
/// Whom a weapon is good against. A boss hurts by touch, so there the reach counts first; against ordinary enemies it counts how many of them one blow hits.
/// The weapons that the chapters name as the best for one strong enemy or for a crowd get their mark for that.
/// </summary>
internal static class Purpose
{
	/// <summary>0 close, 1 a few blocks away, 2 far.</summary>
	private enum Reach { Close, Near, Far }

	// the shape of the shot does not tell the truth about these
	private static readonly Dictionary<string, Reach> known = new()
	{
		["FargowiltasSouls/AcornHammer"] = Reach.Far, ["FargowiltasSouls/EnchantedLifeblade"] = Reach.Far, ["FargowiltasSouls/UmbraRegalia"] = Reach.Far,
		["FargowiltasSouls/SlimeKingsSlasher"] = Reach.Near, ["FargowiltasSouls/MantisBlade"] = Reach.Near, ["FargowiltasSouls/TreeChainsaw"] = Reach.Close,
		// Night's Edge, True Excalibur and the Horseman's Blade cut a wide arc, but the player stands beside the enemy
		["Terraria/273"] = Reach.Near, ["Terraria/674"] = Reach.Near, ["Terraria/1826"] = Reach.Near,
		// Light's Bane leaves its cuts where the blade is, the leaves of the Blade of Grass do not fly far
		["Terraria/46"] = Reach.Close, ["Terraria/190"] = Reach.Near,
		["Terraria/4923"] = Reach.Near, ["Terraria/3858"] = Reach.Far
	};

	private static HashSet<int> best, crowd;
	private static readonly Dictionary<int, (int, int, string, string)?> memo = new();

	private static string Id(int type) => type < ItemID.Count ? "Terraria/" + type : ItemLoader.GetItem(type).FullName;

	/// <summary>Marks from 1 to 3 against bosses and against ordinary enemies, each with its reason. Null for things that are no weapons.</summary>
	public static (int boss, int mob, string whyBoss, string whyMob)? Of(int type)
	{
		if (memo.TryGetValue(type, out var m))
			return m;
		return memo[type] = Count(type);
	}

	private static (int, int, string, string)? Count(int type)
	{
		string kind = Info.KindOf(type);
		var i = ContentSamples.ItemsByType[type];
		// tools and things that throw something harmless are no weapons
		if (kind == null || i.pick > 0 || i.axe > 0 || i.hammer > 0 || i.consumable && i.maxStack > 1 && !i.DamageType.CountsAsClass(DamageClass.Ranged))
			return null;
		if (!Armory.Ours(type))
		{
			// nobody has judged this one by hand: the shot and the description tell how it fights, or they tell nothing
			if (Armory.Judge(type, kind) is not { } j)
				return (0, 0, FargoGuide.T("AutoNone"), FargoGuide.T("AutoNone"));
			bool alone = kind is "minion" or "sentry";
			return (j.reach == 2 ? j.seeks || alone ? 3 : 2 : j.reach + 1, j.hits, FargoGuide.T(alone ? "BossAlone" : j.reach == 2 ? "BossFar" : j.reach == 1 ? "BossNear" : "BossClose"), FargoGuide.T(j.hits == 3 ? "MobMany" : j.hits == 2 ? alone ? "MobAlone" : "MobSome" : "MobOne"));
		}
		if (best == null)
		{
			best = new();
			crowd = new();
			foreach (var a in GuideData.Chapters.Where(c => c.wep != null).SelectMany(c => c.wep.Values))
			{
				best.UnionWith(a.one.Select(GuideData.Item));
				crowd.UnionWith(a.many.Select(GuideData.Item));
			}
		}
		var p = i.shoot > 0 && ContentSamples.ProjectilesByType.TryGetValue(i.shoot, out var q) ? q : null;
		var reach = known.TryGetValue(Id(type), out var r) ? r : kind switch { "blade" => Reach.Close, "spear" or "flail" or "gel" or "whip" => Reach.Near, _ => Reach.Far };
		bool top = best.Contains(type), many = crowd.Contains(type);
		// how many enemies one attack hits
		int hits = many || kind is "blade" or "spear" or "flail" or "whip" or "gel" or "rocket" ? 3 : kind is "minion" or "sentry" ? 2 : kind is "boomerang" or "yoyo" ? 2 : p == null ? 1 : p.aiStyle == ProjAIStyleID.HeldProjectile && (type >= ItemID.Count || !i.CountsAsClass(DamageClass.Melee)) || type >= ItemID.Count && p.aiStyle <= 0 ? 2 : p.penetrate is < 0 or > 2 ? 3 : p.penetrate == 2 ? 2 : 1;
		int boss = reach switch { Reach.Far => top ? 3 : 2, Reach.Near => 2, _ => top ? 2 : 1 };
		// minions fight by themselves, the player may stay away
		string far = kind is "minion" or "sentry" ? "BossAlone" : reach switch { Reach.Far => "BossFar", Reach.Near => "BossNear", _ => top ? "BossRisk" : "BossClose" };
		if (many && !top && boss > 2)
			boss = 2;
		return (boss, hits, FargoGuide.T(far), FargoGuide.T(hits switch { 3 => "MobMany", 2 => kind is "minion" or "sentry" ? "MobAlone" : "MobSome", _ => "MobOne" }));
	}

	/// <summary>Weapons that need the player beside the enemy: fine for hunting, dangerous beside a boss.</summary>
	public static bool Close(int type) => Of(type) is { boss: 1 };
	/// <summary>The marks were counted by the book itself.</summary>
	public static bool Auto(int type) => Of(type) != null && !Armory.Ours(type);

	private const float Line = 18.5f;
	/// <summary>Height of the marks: beside each other when the note is wide enough, otherwise under each other.</summary>
	public static float High(int type, float w) => Of(type) == null ? 0 : w >= Wide ? Line : Line * 2;

	/// <summary>One line: the word and three rings, the counted ones are filled.</summary>
	private static float Marks(string word, int n, float x, float y, float s, Color c, int seed)
	{
		Book.Text(word, x, y, s, Book.Faded);
		float at = x + Book.Width(word, s) + 6;
		for (int i = 0; i < 3; i++)
		{
			float cx = at + i * 13;
			if (i < n)
				for (int k = 0; k < 3; k++)
					Book.Line(new[] { new Vector2(cx + 1.5f + k * 2.6f, y + 12.5f), new Vector2(cx + 3.5f + k * 2.6f, y + 5.5f) }, c, 2.2f, seed + i * 3 + k, .1f);
			Book.Ring(cx, y + 4, 10.5f, 10.5f, i < n ? c : Book.Faded * .7f, 1.2f, seed + i, 1.1f);
		}
		return at + 3 * 13 - x + 6;
	}

	public static void Row(int type, float x, float y, float room, int seed)
	{
		if (Of(type) is not { } o)
			return;
		if (o.boss == 0)
		{
			Book.Text(FargoGuide.T("AutoNone"), x, y, Math.Min(.76f, .76f * room / Math.Max(1, Book.Width(FargoGuide.T("AutoNone"), .76f))), Book.Faded);
			return;
		}
		float w = Marks(FargoGuide.T("ForBoss"), o.boss, x, y, .76f, Book.Red, seed);
		bool two = room < Wide;
		w = Math.Max(w, (two ? 0 : w) + Marks(FargoGuide.T("ForMob"), o.mob, two ? x : x + w, two ? y + Line : y, .76f, Book.Teal, seed + 7));
		if (Book.In(x - 2, y, w, High(type, room) - 1))
			Book.HoverText = FargoGuide.T("ForBoss") + ": " + o.whyBoss + "\n" + FargoGuide.T("ForMob") + ": " + o.whyMob + (Auto(type) ? "\n" + FargoGuide.T("AutoMarks") : "");
	}
	/// <summary>The marks in one short line for a list. True when the mouse is on them and the reasons are told.</summary>
	public static bool Small(int type, float x, float y, float room, int seed)
	{
		if (Of(type) is not { } o)
			return false;
		if (o.boss == 0)
		{
			string no = FargoGuide.T("AutoNone");
			Book.Text(no, x, y, Math.Min(.68f, .68f * room / Math.Max(1, Book.Width(no, .68f))), Book.Faded);
			return false;
		}
		float s = Math.Min(.64f, .64f * (room - 98) / Math.Max(1, Book.Width(FargoGuide.T("ForBoss") + FargoGuide.T("ForMob"), .64f))), w = Marks(FargoGuide.T("ForBoss"), o.boss, x, y - 1, s, Book.Red, seed);
		w += Marks(FargoGuide.T("ForMob"), o.mob, x + w - 3, y - 1, s, Book.Teal, seed + 7) - 3;
		if (!Book.In(x, y, w, 15))
			return false;
		Book.HoverText = FargoGuide.T("ForBoss") + ": " + o.whyBoss + "\n" + FargoGuide.T("ForMob") + ": " + o.whyMob + (Auto(type) ? "\n" + FargoGuide.T("AutoMarks") : "");
		return true;
	}
	/// <summary>Width of the row above.</summary>
	public static float Wide => Book.Width(FargoGuide.T("ForBoss"), .76f) + Book.Width(FargoGuide.T("ForMob"), .76f) + 2 * 51;
}

/// <summary>The same marks on the page of the weapon, with the reasons in words.</summary>
internal class ForWhom : Block
{
	private readonly int type, seed;
	private readonly List<string> a, b;
	private const float S = .88f, L = 19.6f;
	public ForWhom(int type, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		W = Math.Max(w, Purpose.Wide);
		var o = Purpose.Of(type).Value;
		a = Fit(FargoGuide.T("ForBoss") + ": " + o.whyBoss, W, S);
		b = Fit(FargoGuide.T("ForMob") + ": " + o.whyMob, W, S);
		H = Purpose.High(type, W) + 6 + (a.Count + b.Count) * L + 4;
	}
	public override void Draw(float x, float y)
	{
		Purpose.Row(type, x, y, W, seed);
		y += Purpose.High(type, W);
		Text(a, x, y + 4, S, L, Book.Ink);
		Text(b, x, y + 6 + a.Count * L, S, L, Book.Ink);
	}
}
