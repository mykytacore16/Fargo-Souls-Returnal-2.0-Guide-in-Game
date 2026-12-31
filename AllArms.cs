using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>One weapon in one short row: picture, name and its marks. For weapons nobody has judged it says so.</summary>
internal class ArmRow : Block
{
	public const float Size = 210, Tall = 42;
	private readonly int type, seed;
	private readonly string name;
	private readonly List<string> lines;
	private readonly float s;
	public ArmRow(int type, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		(W, H) = (w, Tall);
		name = Lang.GetItemNameValue(type);
		s = Math.Clamp(.86f * (W - 44) / Math.Max(1, Book.Width(name, .86f)), .58f, .86f);
		// a very long name takes two lines instead of running into the next column
		lines = Book.Width(name, s) > W - 42 ? Fit(name, W - 44, s) : new() { name };
	}
	public override IEnumerable<int> Things => new[] { type };
	public override void Draw(float x, float y)
	{
		Book.Thing(type, x, y, 38, 38, max: 1.7f);
		bool on = Book.In(x, y, W, Tall - 2);
		for (int i = 0; i < lines.Count; i++)
			Book.Text(lines[i], x + 44, y - 1 + (.86f - s) * 9 + (i - (lines.Count - 1) * .62f) * 11.5f, s, on ? Book.Red : Book.Accent);
		if (!Purpose.Small(type, x + 44, y + 19, W - 44, seed) && on)
			Book.Lead(type, name + (Armory.Ours(type) ? "" : "\n" + FargoGuide.T("GearMod", ItemLoader.GetItem(type).Mod.DisplayName)));
	}
}

/// <summary>A weapon of another mod with everything the book could find out about it.</summary>
internal class Stranger : Block
{
	private readonly int type, seed;
	private readonly List<string> name, kind, why, way;
	private readonly float lie, tw, mark;
	private const float Box = 44, NS = .90f, KS = .78f, TS = .82f, FS = .75f;
	public Stranger(int type, int seed, float w)
	{
		this.type = type;
		this.seed = seed;
		W = w;
		lie = Math.Min(Book.Wide(type, Box), w * .4f);
		tw = W - lie - 8;
		name = Fit(Lang.GetItemNameValue(type), tw, NS);
		kind = Fit(Info.Kind(type), tw, KS);
		string say = Info.Effect(type);
		why = Fit(say.Length > 130 ? "" : say, tw, TS);
		way = Fit(Armory.Way(type), tw, FS);
		way.AddRange(Fit(FargoGuide.T("GearMod", Info.Clean(ItemLoader.GetItem(type).Mod.DisplayName)), tw, FS));
		mark = Purpose.High(type, tw);
		H = Math.Max(Box + 4, name.Count * NS * 22 + kind.Count * KS * 22.5f + mark + why.Count * TS * 22.5f + way.Count * FS * 22.5f + 3) + 3;
	}
	public override IEnumerable<int> Things => new[] { type };
	public override void Draw(float x, float y)
	{
		Book.Thing(type, x, y, lie, Box, max: 1.7f);
		float tx = x + lie + 8;
		Text(name, tx, y - 1, NS, NS * 22, Book.Accent);
		y += name.Count * NS * 22 + 1;
		Text(kind, tx, y, KS, KS * 22.5f, Book.Teal);
		y += kind.Count * KS * 22.5f;
		Purpose.Row(type, tx, y, tw, seed);
		y += mark;
		Text(why, tx, y, TS, TS * 22.5f, Book.Ink);
		y += why.Count * TS * 22.5f;
		Text(way, tx, y, FS, FS * 22.5f, Book.Faded);
	}
}

internal static partial class Pages
{
	/// <summary>Weapons that do exactly the same and differ only in numbers: swords without a shot, plain bows, plain guns, staves with one gem bolt. 0 for a weapon that is like no other.</summary>
	private static int Twin(int type)
	{
		if (type >= ItemID.Count)
			return 0;
		var i = ContentSamples.ItemsByType[type];
		var p = i.shoot > 0 && ContentSamples.ProjectilesByType.TryGetValue(i.shoot, out var q) ? q : null;
		return Info.KindOf(type) switch
		{
			"blade" when i.shoot <= 0 => 1,
			"bow" when i.shoot == ProjectileID.WoodenArrowFriendly => 2,
			"gun" when i.shoot == ProjectileID.PurificationPowder => 3,
			"spear" => 4,
			"yoyo" => 5,
			"boomerang" => 6,
			"flail" when p?.aiStyle == ProjAIStyleID.Flail => 7,
			"magic" when p?.aiStyle == ProjAIStyleID.GemStaffBolt => 8,
			_ => 0
		};
	}

	/// <summary>All that became new since the boss before: every weapon with its marks, the best of those that are alike, and the alike ones in one heap.</summary>
	private static void Everything(Chapter c, string cls)
	{
		var all = Armory.Fresh(c, cls);
		if (all.Count == 0)
			return;
		var like = all.Where(Armory.Ours).GroupBy(Twin).Where(g => g.Key != 0 && g.Count() > 1).Select(g => g.OrderByDescending(Armory.Power).ToList()).ToList();
		var worse = like.SelectMany(l => l.Skip(l[0] is var _ && l.Count > 6 ? 2 : 1)).ToHashSet();
		var ours = all.Where(t => Armory.Ours(t) && !worse.Contains(t)).ToList();
		var mods = all.Where(t => !Armory.Ours(t)).ToList();
		if (cls == null)
		{
			// the page for everybody: only pictures, sorted by class
			var lanes = new[] { "melee", "ranged", "magic", "summon" }.Select(k => (FargoGuide.T("Class" + k), ours.Where(t => Armory.Class(t) == k).Take(24).Select(t => (t, (string)null)).ToList())).Where(q => q.Item2.Count > 0).ToList();
			if (lanes.Count > 0)
			{
				int seed = note++;
				Head("AllNew", w => new WorldLanes(lanes, seed, w, 34, 104), 424);
			}
			if (mods.Count > 0)
				Heap(mods.Take(72).Select(t => (new[] { t }, (string)null)).ToList(), 36, "AllNewMods");
			return;
		}
		Rows(ours, "AllNew", "AllNewText");
		if (like.Count > 0)
		{
			int seed = note++;
			var lanes = like.Select(l => (FargoGuide.T("LikeAs", Lang.GetItemNameValue(l[0])), l.Where(worse.Contains).Select(t => (t, (string)null)).ToList())).Where(q => q.Item2.Count > 0).ToList();
			Head("AllLike", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("AllLikeText"), .84f, Book.Faded, w), new WorldLanes(lanes, seed, w, 34, 150) }, 6), 330, 424);
		}
		Rows(mods, "AllNewMods", "OtherModsText");
	}

	private static void Rows(List<int> l, string head, string text)
	{
		// the first part shares its page with the heading
		for (int at = 0, n; at < l.Count; at += n)
		{
			n = Math.Min(l.Count - at, at == 0 ? 14 : 20);
			// a lonely row on a page of its own looks forgotten: this table gives it some of its rows
			if (l.Count - at - n is > 0 and < 6)
				n = Math.Max(2, (l.Count - at - 6) / 2 * 2);
			int seed = note;
			List<int> part;
			// long names make a table higher: it never gets higher than the paper
			do
				part = l.Skip(at).Take(n).ToList();
			while (n > 4 && Table(424).H > Foot - (at == 0 ? 110 : 8) && (n -= 2) > 0);
			note += n;
			Block Table(float w) => new Grid(part.Select((t, i) => (Func<float, Block>)(z => new ArmRow(t, seed + i, z))), w);
			var widths = n < 4 ? new[] { 210f, 230 } : new[] { 424f };
			if (at == 0)
				Head(head, w => new Pile(new Block[] { new TextBlock(FargoGuide.T(text), .84f, Book.Faded, w), Table(w) }, 6), widths);
			else
				Place(Table, widths);
		}
	}

	/// <summary>The best weapons of other mods for this boss, each with the way to get it.</summary>
	private static void OtherMods(Chapter c, string cls)
	{
		if (cls == null)
			return;
		var l = Armory.Strangers(c, cls, 4);
		if (l.Count == 0)
			return;
		int seed = note;
		note += l.Count;
		Head("OtherMods", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("OtherModsText"), .84f, Book.Faded, w), new Stranger(l[0], seed, w) }, 6), 230, 270, 310);
		for (int i = 1; i < l.Count; i++)
		{
			int n = i;
			Place(w => new Stranger(l[n], seed + n, w), 208, 230, 260, 300);
		}
	}
}
