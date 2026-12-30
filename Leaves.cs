using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>Turning pages: one leaf for the next page, a whole stack of them when a link leads far away.</summary>
internal static partial class Book
{
	/// <summary>Frames one leaf is in the air and the pause between two leaves.</summary>
	private const float Fly = 17, Gap = 3.4f, Fade = 6;
	private const float Spine = 500, LeafW = 468, LeafY = 13, LeafH = 556;
	private static int leaves = 1, rustled;
	private static List<Page> before = new();
	private static int beforeSpread;
	private static float Frames => Fly + (leaves - 1) * Gap + Fade;

	/// <summary>Starts the turn. Called while the old pages are still there.</summary>
	private static void Flip(int dir, int count)
	{
		turnDir = dir;
		leaves = Math.Clamp(count, 1, 9);
		before = pages;
		beforeSpread = Spread;
		turn = 0;
		rustled = 0;
	}

	private static void Leaves(float alpha)
	{
		void Side(List<Page> l, int spread, int i, float a)
		{
			int n = spread * 2 + i;
			if (n < 0 || n >= l.Count || a <= 0)
				return;
			Alpha = alpha * a;
			l[n].Draw(i == 0 ? 42 : 522);
			Flush();
		}
		if (turn >= 1 || before.Count == 0)
		{
			Side(pages, Spread, 0, 1);
			Side(pages, Spread, 1, 1);
			return;
		}
		// the old pages must not react to the mouse any more
		bool mouse = Mouse;
		Mouse = false;
		float t = turn * Frames;
		int to = turnDir > 0 ? 0 : 1, from = 1 - to;
		float Part(int j) => MathHelper.Clamp((t - j * Gap) / Fly, 0, 1);
		float first = Part(0), last = Part(leaves - 1), fade = MathHelper.Clamp((t - Frames + Fade) / Fade, 0, 1);
		// the side the leaves come from: the new page lies under the stack
		if (last > 0)
			Side(pages, Spread, from, 1);
		else
			Flat(from, leaves - 1, 1);
		// the side they fall on: the old page until the first one has landed, then the new one shows through
		if (first < 1)
			Side(before, beforeSpread, to, 1);
		else if (last >= 1)
		{
			Side(pages, Spread, to, 1);
			Flat(to, leaves - 1, 1 - fade);
		}
		else
			for (int j = leaves - 1; j >= 0; j--)
				if (Part(j) >= 1)
				{
					Flat(to, j, 1);
					break;
				}
		Alpha = alpha;
		// the ones that have not started yet are deeper in the stack, so the last one is drawn first
		for (int j = leaves - 1; j >= 0; j--)
			if (Part(j) is > 0 and < .5f)
				Bent(j, Part(j));
		for (int j = 0; j < leaves; j++)
			if (Part(j) is >= .5f and < 1)
				Bent(j, Part(j));
		for (; rustled < leaves && t >= rustled * Gap; rustled++)
			SoundEngine.PlaySound(SoundID.Grass with { Volume = leaves > 1 ? .22f : .34f, Pitch = .35f + rustled * .05f, PitchVariance = .2f, MaxInstances = 6 });
		Mouse = mouse;

		void Flat(int side, int j, float a)
		{
			if (a <= 0)
				return;
			Alpha = alpha * a;
			Img(Tex("Leaf" + (j * 2 + side) % 6), side == 0 ? Spine - LeafW : Spine, LeafY, LeafW, LeafH, Color.White, null, side == 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
		}
	}

	/// <summary>A leaf in the air. It is cut into narrow strips, each of them has its own slope, so the paper bends.</summary>
	private static void Bent(int j, float p)
	{
		p = p * p * (3 - 2 * p);
		const int N = 26;
		float a = MathHelper.Pi * p, bend = MathF.Sin(a) * 1.15f, x = 0, z = 0, step = LeafW / N;
		var pix = Tex("Pixel");
		// its shadow on the page below
		float reach = MathF.Cos(a) * LeafW;
		if (turnDir < 0)
			reach = -reach;
		for (int i = 0; i < 10; i++)
		{
			float w = Math.Abs(reach) / 10 + 3, sx = Spine + reach * i / 10;
			Img(pix, reach < 0 ? sx - w : sx, LeafY + 4, w, LeafH - 6, new Color(60, 34, 22) * (.13f * MathF.Sin(a)));
		}
		for (int i = 0; i < N; i++)
		{
			float u = (i + .5f) / N, slope = a + bend * (u - .55f);
			float nx = x + MathF.Cos(slope) * step, nz = z + MathF.Sin(slope) * step;
			float x0 = turnDir > 0 ? x : -x, x1 = turnDir > 0 ? nx : -nx;
			bool back = x1 < x0;
			var t = Tex("Leaf" + (j * 2 + (back ? 0 : 1)) % 6);
			float left = Math.Min(x0, x1), width = Math.Max(.6f, Math.Abs(x1 - x0) + .7f), lift = (z + nz) / 2;
			// strips of the sheet run from the spine outwards on both sides
			var src = new Rectangle((int)(t.Width * (float)i / N), 0, Math.Max(1, t.Width / N), t.Height);
			float light = .80f + .20f * Math.Abs(MathF.Cos(slope));
			if (back)
				light *= .97f;
			Img(t, Spine + left, LeafY - lift * .075f, width, LeafH + lift * .035f, new Color(light, light * .985f, light * .96f), src, back ? SpriteEffects.FlipHorizontally : SpriteEffects.None);
			x = nx;
			z = nz;
		}
		// thin edge of the paper
		float ex = Spine + (turnDir > 0 ? x : -x);
		Img(pix, ex - .8f, LeafY - z * .075f, 1.6f, LeafH + z * .035f, new Color(120, 86, 60) * .55f);
	}
}
