using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace FargoGuide;

/// <summary>
/// Turning pages. Both spreads are painted into pictures first, so the sheet in the air carries the page that was read on its face and the coming page on its back.
/// Nothing is swapped when it lands. A link that leads far away turns a few sheets one after another.
/// </summary>
internal static partial class Book
{
	/// <summary>How long a sheet is in the air and how much later the next one follows, in sixtieths of a second.</summary>
	private const float Fly = 21, Gap = 2.6f;
	/// <summary>The paper of one page.</summary>
	private const float Spine = 500, LeafW = 474, LeafY = 8, LeafH = 562;
	private static int leaves = 1, rustled;
	private static List<Page> before = new();
	private static int beforeSpread;
	private static Foot beforeFoot;
	private static float Frames => Fly + (leaves - 1) * Gap;

	private static RenderTarget2D old, fresh2;
	/// <summary>The old spread is painted once, the new one in every frame: its drawings may still be on their way.</summary>
	private static bool painted, ready2;
	private static BasicEffect paper;

	/// <summary>Starts the turn. Called while the old pages are still there.</summary>
	private static void Flip(int dir, int count)
	{
		turnDir = dir;
		leaves = count <= 1 ? 1 : Math.Clamp(1 + count / 2, 2, 4);
		(before, beforeSpread, beforeFoot) = (pages, Spread, FootNow());
		turn = 0;
		if (count > 1)
			queue = 0;
		rustled = 0;
		painted = ready2 = false;
	}

	internal static void DropLeaves()
	{
		var (a, b, c) = (old, fresh2, paper);
		(old, fresh2, paper) = (null, null, null);
		(bound, staged) = (false, false);
		Settle();
		painted = ready2 = false;
		if (a != null || b != null || c != null)
			Main.QueueMainThreadAction(() => { a?.Dispose(); b?.Dispose(); c?.Dispose();});
	}

	/// <summary>Before anything else of the frame is drawn, the only moment when other pictures may be painted without harm to the screen.</summary>
	internal static void Prepaint(GameTime _)
	{
		bool cover = Open && staged && turn >= 1;
		if (!Open || !cover && (turn >= 1 || before.Count == 0) || Main.gameMenu)
			return;
		var d = Main.graphics.GraphicsDevice;
		int w = d.PresentationParameters.BackBufferWidth, h = d.PresentationParameters.BackBufferHeight;
		RenderTarget2D Canvas(RenderTarget2D t)
		{
			if (t != null && t.Width == w && t.Height == h && !t.IsContentLost)
				return t;
			t?.Dispose();
			painted = false;
			return new RenderTarget2D(d, w, h, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
		}
		old = Canvas(old);
		fresh2 = Canvas(fresh2);
		var (sb, mouse, alpha, k, o) = (Sb, Mouse, Alpha, K, O);
		(Sb, Mouse, Alpha, raster) = (Main.spriteBatch, false, 1, null);
		if (cover)
		{
			(K, O) = (Rest, home);
			(front, third) = (Canvas(front), Canvas(third));
		}
		try
		{
			if (cover)
			{
				if (!bound)
				{
					d.SetRenderTarget(front);
					d.Clear(Color.Transparent);
					Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
					Front();
					Sb.End();
				}
				// the drawings of these pages may still be on their way, while the cover hides them they are painted again and again
				for (; primed < 2 || primed < 16 && clock > (primed - 2) * .7f; primed++)
					Spread2(primed % 2 == 0 ? old : third, pages, (Spread + 1 + primed % 2) % Spreads, FootNow());
				Spread2(fresh2, pages, Spread, FootNow());
				(bound, painted) = (true, false);
				return;
			}
			if (!painted)
				Spread2(old, before, beforeSpread, beforeFoot);
			painted = true;
			Spread2(fresh2, pages, Spread, FootNow());
			ready2 = true;
		}
		finally
		{
			d.SetRenderTarget(null);
			(Sb, Mouse, Alpha, K, O) = (sb, mouse, alpha, k, o);
		}

		void Spread2(RenderTarget2D to, List<Page> l, int spread, Foot foot)
		{
			d.SetRenderTarget(to);
			d.Clear(Color.Transparent);
			Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
			Crisp(() => Img(Tex("Book"), 0, 0, W, H, Color.White));
			for (int i = 0; i < 2; i++)
				if (spread * 2 + i < l.Count)
				{
					l[spread * 2 + i].Draw(i == 0 ? 42 : 522);
					Flush();
				}
			Footing(foot);
			Sb.End();
		}
	}

	private static void Leaves(float alpha)
	{
		void Side(List<Page> l, int spread, int i)
		{
			int n = spread * 2 + i;
			if (n >= l.Count)
				return;
			Alpha = alpha;
			l[n].Draw(i == 0 ? 42 : 522);
			Flush();
		}
		if (turn >= 1 || before.Count == 0)
		{
			Side(pages, Spread, 0);
			Side(pages, Spread, 1);
			return;
		}
		// the old pages must not react to the mouse any more
		bool mouse = Mouse;
		Mouse = false;
		if (!ready2)
		{
			// the click came in this very frame: the old spread stays until the pictures are painted
			Side(before, beforeSpread, 0);
			Side(before, beforeSpread, 1);
			Alpha = alpha;
			Footing(beforeFoot);
			Mouse = mouse;
			return;
		}
		Alpha = alpha;
		float t = turn * Frames, ui = Main.UIScale;
		// where the first sheet comes from the new page is seen at once, on the other side the old one until something covers it
		void Half(RenderTarget2D from, bool right)
		{
			float x0 = right ? Spine : Spine - LeafW - 2;
			Vector2 a = P(x0, LeafY - 4) * ui, b = P(x0 + LeafW + 2, LeafY + LeafH) * ui;
			var src = new Rectangle((int)MathF.Round(a.X), (int)MathF.Round(a.Y), (int)MathF.Round(b.X) - (int)MathF.Round(a.X), (int)MathF.Round(b.Y) - (int)MathF.Round(a.Y));
			Sb.Draw(from, new Vector2(src.X, src.Y) / ui, src, Color.White * alpha, 0, Vector2.Zero, 1 / ui, SpriteEffects.None, 0);
		}
		bool landed = t >= Fly;
		Crisp(() =>
		{
			Half(fresh2, turnDir > 0);
			Half(landed ? fresh2 : old, turnDir < 0);
		});
		Sb.End();
		// what has not yet passed the middle lies in the order of the stack, what has passed it the other way round
		for (int j = leaves - 1; j >= 0; j--)
			if (Part(j) is > 0 and < .5f)
				Sheet(j, Part(j), alpha);
		for (int j = 0; j < leaves; j++)
			if (Part(j) is >= .5f and < 1)
				Sheet(j, Part(j), alpha);
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
		for (; rustled < leaves && t >= rustled * Gap; rustled++)
			SoundEngine.PlaySound(SoundID.Grass with { Volume = leaves > 1 ? .22f : .34f, Pitch = .35f + rustled * .05f, PitchVariance = .2f, MaxInstances = 6 });
		Mouse = mouse;

		// a hand is quick at the beginning and lays the page down gently
		float Part(int j)
		{
			float q = MathF.Pow(MathHelper.Clamp((t - j * Gap) / Fly, 0, 1), .82f);
			return q * q * (3 - 2 * q);
		}
	}

	private static readonly VertexPositionColorTexture[] mesh = new VertexPositionColorTexture[2 * (Bends + 1)];
	private const int Bends = 40;

	/// <summary>One sheet in the air. Its free edge goes first and the rest follows, so the paper is bent; near the eye it is a little larger.</summary>
	/// <param name="p">0: lies where it was, 1: has landed on the other side.</param>
	private static void Sheet(int j, float p, float alpha)
	{
		var d = Main.graphics.GraphicsDevice;
		paper ??= new BasicEffect(d) { VertexColorEnabled = true, TextureEnabled = true, World = Matrix.Identity, View = Matrix.Identity };
		var port = d.Viewport;
		paper.Projection = Matrix.CreateOrthographicOffCenter(0, port.Width, port.Height, 0, 0, 1);
		(d.BlendState, d.DepthStencilState, d.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
		float ui = Main.UIScale, a = MathHelper.Pi * p, up = MathF.Sin(a), step = LeafW / Bends;
		const float eye = 3300, middle = LeafY + LeafH * .55f;
		Span<float> xs = stackalloc float[Bends + 1], zs = stackalloc float[Bends + 1], slope = stackalloc float[Bends + 1];
		for (int i = 0; i <= Bends; i++)
		{
			slope[i] = a + up * 1.05f * (i / (float)Bends - .52f);
			if (i == 0)
				continue;
			float mid = (slope[i] + slope[i - 1]) / 2;
			xs[i] = xs[i - 1] + MathF.Cos(mid) * step;
			zs[i] = zs[i - 1] + MathF.Sin(mid) * step;
		}
		Vector2 At(float x, float z, float y)
		{
			float near = 1 + z / eye;
			return P(Spine + turnDir * x * near, middle + (y - middle) * near) * ui;
		}

		// its shadow: on the page below it and, thinner, on the other side of the spine
		var pix = Tex("Pixel");
		float reach = xs[Bends], soft = 26 + 60 * up;
		void Dark(float x0, float x1, float a0, float a1)
		{
			d.Textures[0] = pix;
			Color c0 = new Color(34, 18, 14) * (a0 * alpha), c1 = new Color(34, 18, 14) * (a1 * alpha);
			c0.A = (byte)(255 * a0 * alpha);
			c1.A = (byte)(255 * a1 * alpha);
			x0 = MathHelper.Clamp(x0, -LeafW, LeafW);
			x1 = MathHelper.Clamp(x1, -LeafW, LeafW);
			Quad(pix, P(Spine + turnDir * x0, LeafY) * ui, P(Spine + turnDir * x1, LeafY + LeafH) * ui, c0, c1);
		}
		float s = MathF.Sign(reach) is var g && g == 0 ? 1 : g;
		Dark(0, reach, .26f * up, .20f * up);
		Dark(reach, reach + s * soft, .20f * up, 0);
		Dark(0, -s * 70, .16f * up, 0);

		// strips that look at the reader with the same side are drawn together, from the spine outwards
		for (int from = 0; from < Bends;)
		{
			bool back = xs[from + 1] < xs[from];
			int to = from + 1;
			while (to < Bends && xs[to + 1] < xs[to] == back)
				to++;
			// only the first sheet still shows the page that was read
			var face = back || j > 0 ? fresh2 : old;
			float side = back ? -turnDir : turnDir;
			for (int i = from; i <= to; i++)
			{
				float u = i / (float)Bends * LeafW, tilt = Math.Abs(MathF.Sin(slope[i])), light = 1 - (back ? .20f : .27f) * tilt;
				Vector2 t0 = P(Spine + side * u, LeafY) * ui, t1 = P(Spine + side * u, LeafY + LeafH) * ui, v0 = At(xs[i], zs[i], LeafY), v1 = At(xs[i], zs[i], LeafY + LeafH);
				var c = new Color(light, light * .99f, light * .965f) * alpha;
				mesh[2 * (i - from)] = new(new Vector3(v0, 0), c, new Vector2(t0.X / face.Width, t0.Y / face.Height));
				mesh[2 * (i - from) + 1] = new(new Vector3(v1, 0), c, new Vector2(t1.X / face.Width, t1.Y / face.Height));
			}
			Draw(face, SamplerState.LinearClamp, 2 * (to - from));
			from = to;
		}
		// the thin edge of the paper
		Vector2 e0 = At(xs[Bends], zs[Bends], LeafY), e1 = At(xs[Bends], zs[Bends], LeafY + LeafH);
		var edge = new Color(120, 92, 66) * (alpha * up * .8f);
		Quad(pix, e0 - new Vector2(1, 0), e1 + new Vector2(1, 0), edge, edge);

		void Quad(Texture2D t, Vector2 a0, Vector2 b1, Color c0, Color c1)
		{
			mesh[0] = new(new Vector3(a0.X, a0.Y, 0), c0, Vector2.Zero);
			mesh[1] = new(new Vector3(a0.X, b1.Y, 0), c0, Vector2.UnitY);
			mesh[2] = new(new Vector3(b1.X, a0.Y, 0), c1, Vector2.UnitX);
			mesh[3] = new(new Vector3(b1.X, b1.Y, 0), c1, Vector2.One);
			Draw(t, SamplerState.PointClamp, 2);
		}
		void Draw(Texture2D t, SamplerState how, int count)
		{
			paper.Texture = t;
			foreach (var pass in paper.CurrentTechnique.Passes)
			{
				pass.Apply();
				d.SamplerStates[0] = how;
				d.DrawUserPrimitives(PrimitiveType.TriangleStrip, mesh, 0, count);
			}
		}
	}
}
