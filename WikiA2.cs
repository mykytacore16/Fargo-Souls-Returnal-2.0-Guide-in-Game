using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace FargoGuide;

/// <summary>Explains the marks of the steps of a fight: which of them happen only in Eternity Mode.</summary>
internal class Legend : Block
{
	private readonly bool ring;
	private readonly List<string> text;
	private const float S = .82f, L = 18.8f;
	/// <param name="mark">The same as in a step. 1: the whole fight is told for Eternity Mode, 2: some steps have a double ring.</param>
	public Legend(int mark, float w)
	{
		ring = mark == 2;
		W = w;
		text = Fit(FargoGuide.T(ring ? "A2Double" : "A2Whole"), w - (ring ? 32 : 0), S);
		H = Math.Max(ring ? 22 : 0, text.Count * L) + 4;
	}
	public override void Draw(float x, float y)
	{
		if (ring)
		{
			Book.Ring(x + 4, y + 2, 13, 14, Book.Teal, 1.4f, 3);
			Book.Ring(x, y - 2, 21, 22, Book.Teal, 1.1f, 8);
		}
		Text(text, x + (ring ? 32 : 0), y, S, L, Book.Teal);
	}
}

internal static partial class Pages
{
	/// <summary>Ways to a thing that were already told in this chapter, and the thing they were told for.</summary>
	private static readonly Dictionary<string, int> waysTold = new();

	/// <summary>The thing whose note has already told the same way in full, or 0.</summary>
	private static int SameWay(int type)
	{
		if (GuideData.ByType.TryGetValue(type, out var e) && e.cr == 1 || GuideData.Source(type) is not { Length: > 50 } way || waysTold.TryAdd(way, type))
			return 0;
		return waysTold[way] == type ? 0 : waysTold[way];
	}

	/// <summary>A large title with some advice never stands alone: the first section and its first thing go together with it.</summary>
	/// <returns>The other things of the section.</returns>
	private static List<int[]> Opening(string head, string text, string section, List<int[]> l)
	{
		int first = Enumerable.Range(0, Math.Min(3, l.Count)).OrderBy(i => new Pick(l[i], 0, 250).H).First(), seed = rng.Next(1000), one = note++, same = SameWay(l[first][0]);
		var t = l[first];
		Head(head, w => new Pile(new Block[] { new TextBlock(FargoGuide.T(text), .90f, Book.Ink, w), new Titled(new Heading(FargoGuide.T(section), .37f, seed, 236), new Pick(t, one, Math.Min(w, 290), false, same), seed) }, 4), 300, 360, 430);
		return l.Where((_, i) => i != first).ToList();
	}

	/// <summary>Everything a Soul needs and nobody gives: things with the same story share one note, and what the tree has just explained is not told twice.</summary>
	private static void Gather(Chapter c)
	{
		var told = c.tree.Where(p => p.link == null && p.kids is not { Count: > 0 }).Select(p => p.i).ToHashSet();
		// by place, so that one trip brings several things
		var all = c.get.SelectMany(p => p.l.Where(q => !told.Contains(q.i) && GuideData.Item(q.i) > 0).GroupBy(q => q.t[0]).SelectMany(g => g.Chunk(12)).Select(g => (l: g.ToList(), p.p, seed: note++))).ToList();
		if (all.Count == 0)
			return;
		// from here on nothing slips into a hole in front of its own title
		dense = false;
		int first = Enumerable.Range(0, Math.Min(3, all.Count)).OrderBy(i => new Gain(all[i].l, all[i].p, 0, 250).H).First();
		var one = all[first];
		all.RemoveAt(first);
		Head("Gather", w => new Pile(new Block[] { new TextBlock(FargoGuide.T("GatherText"), .88f, Book.Ink, w), new Gain(one.l, one.p, one.seed, Math.Min(w, 290)) }, 4), 300, 360, 430);
		Batch(all.Select(z => (Func<float, Block>)(w => new Gain(z.l, z.p, z.seed, w))), null, false, new[] { 204f, 212, 224, 250, 290 });
		dense = true;
	}
}

internal static partial class Book
{
	/// <summary>A boss on a photo stands there as it is, not as the icon of the map.</summary>
	internal static void Boss(int npc, string chapter, float x, float y, float w, float h)
	{
		// both royal slimes are put together from several layers, only their icons show them whole
		if (npc is NPCID.KingSlime or NPCID.QueenSlimeBoss)
			Symbol(chapter, x + w / 2, y + h / 2, h * .70f);
		// the sheet of Deviantt holds two of her side by side, but there is a picture of her alone
		else if (chapter == "devi" && ModContent.RequestIfExists<Texture2D>("FargowiltasSouls/Assets/Textures/Content/Bosses/DeviBoss/DeviBoss_Still", out var still, AssetRequestMode.ImmediateLoad))
			Pixels(still.Value, null, x + w / 2, y + h / 2, w, h);
		else
			Mob(npc, x, y, w, h, link: false, exact: true);
	}
}
