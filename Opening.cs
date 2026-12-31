using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;

namespace FargoGuide;

/// <summary>The book is opened: it lies closed on the table, its cover turns over, then the tongues and the panels slide out from under it.</summary>
internal static partial class Book
{
	/// <summary>From the closed book to the last tongue, in sixtieths of a second, and which part of it the cover needs.</summary>
	private const float Unfolding = 42, Covering = .58f;
	/// <summary>0: closed, 1: everything is in its place.</summary>
	private static float opening = 1;
	/// <summary>The pictures of the pages and of the cover are painted.</summary>
	private static bool bound, placed;
	private static int waited;
	private static RenderTarget2D front;
	/// <summary>Where the open book lies. During the opening the origin is somewhere beside it.</summary>
	private static Vector2 home;

	private static float Smooth(float t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);

	/// <summary>How far the cover has turned, 1 when it lies on the table.</summary>
	private static float Turned => Smooth(MathF.Pow(Math.Clamp((opening / Covering - .18f) / .82f, 0, 1), .9f));

	/// <summary>Something that slides out goes a little too far and comes back.</summary>
	private static float Slid(float from, float length)
	{
		float t = Math.Clamp((opening - from) / length, 0, 1) - 1;
		return 1 + 1.9f * t * t * t + .9f * t * t;
	}

	/// <summary>Draws something away from its place, in units of the book.</summary>
	private static void Away(float dx, float dy, Action draw)
	{
		var was = O;
		O += new Vector2(dx, dy) * K;
		draw();
		O = was;
	}

	/// <summary>The front of the closed book with the Soul of Eternity in its medal.</summary>
	private static void Front()
	{
		Crisp(() =>
		{
			Img(Tex("Cover"), 500, 0, 500, H, Color.White);
			int soul = GuideData.Item("FargowiltasSouls/EternitySoul");
			if (soul <= 0)
				return;
			Main.instance.LoadItem(soul);
			var t = TextureAssets.Item[soul].Value;
			var src = Main.itemAnimations[soul]?.GetFrame(t) ?? t.Bounds;
			float z = MathF.Max(1, MathF.Floor(150f / Math.Max(src.Width, src.Height) * 2) / 2);
			Img(t, 758 - src.Width * z / 2, 276 - src.Height * z / 2, src.Width * z, src.Height * z, Color.White, src);
		});
		string s = FargoGuide.T("CoverName");
		float big = Math.Min(1.5f, 1.5f * 320 / Width(s, 1.5f, true)), x = 758 - Width(s, big, true) / 2;
		Text(s, x + 2, 427, big, new Color(60, 12, 46), true);
		Text(s, x, 424, big, new Color(244, 200, 84), true);
	}

	/// <summary>The right half lies still, the cover turns around the spine and brings the left page on its back.</summary>
	private static void Unfold()
	{
		float ui = Main.UIScale, p = Turned, a = MathHelper.Pi * p, up = MathF.Sin(a), show = Math.Clamp(opening / .10f, 0, 1);
		Vector2 go = (O - home) * ui;
		Vector2 At0(float x, float y) => (home + new Vector2(x, y) * K) * ui;
		Vector2 r0 = At0(500, -4), r1 = At0(W + 4, H + 4);
		var right = new Rectangle((int)MathF.Round(r0.X), (int)MathF.Round(r0.Y), (int)MathF.Round(r1.X) - (int)MathF.Round(r0.X), (int)MathF.Round(r1.Y) - (int)MathF.Round(r0.Y));
		if (p > 0)
			Crisp(() => Sb.Draw(fresh2, (new Vector2(right.X, right.Y) + go) / ui, right, Color.White * show, 0, Vector2.Zero, 1 / ui, SpriteEffects.None, 0));
		Sb.End();
		var d = Main.graphics.GraphicsDevice;
		Easel(d);
		const int parts = 24;
		const float wide = 496, eye = 2300, middle = H * .55f;
		Vector2 At(float along, float y)
		{
			float near = 1 + up * along / eye;
			return P(Spine + MathF.Cos(a) * along * near, middle + (y - middle) * near) * ui;
		}
		// the shadow of the cover on the page and on the table
		float edge = MathF.Cos(a) * wide, dark = .34f * up;
		var pix = Tex("Pixel");
		Color Shade(float q) => new(0, 0, 0, (int)(255 * q * show));
		Slab(d, pix, P(Spine, 6) * ui, P(Spine + (edge > 0 ? Math.Min(wide - 16, edge + 90) : 60), H - 10) * ui, Shade(dark), Shade(edge > 0 ? dark * .2f : 0));
		bool back = a > MathHelper.PiOver2;
		var face = back ? fresh2 : front;
		float light = 1 - (back ? .30f : .38f) * up;
		var c = new Color(light, light * .985f, light * .97f) * show;
		c.A = (byte)(255 * show);
		for (int i = 0; i <= parts; i++)
		{
			float u = wide * i / parts;
			Vector2 t0 = At0(Spine + (back ? -u : u), -4), t1 = At0(Spine + (back ? -u : u), H + 4), v0 = At(u, -4), v1 = At(u, H + 4);
			mesh[2 * i] = new(new Vector3(v0, 0), c, new Vector2(t0.X / face.Width, t0.Y / face.Height));
			mesh[2 * i + 1] = new(new Vector3(v1, 0), c, new Vector2(t1.X / face.Width, t1.Y / face.Height));
		}
		Stripe(d, face, SamplerState.LinearClamp, 2 * parts);
		// the board has a thickness that is seen when it stands upright
		Vector2 e0 = At(wide - 12, 4), e1 = At(wide - 12, H - 8);
		if (up > .2f)
			Slab(d, pix, e0 - new Vector2(3 * up * K, 0), e1 + new Vector2(3 * up * K, 0), new Color(56, 12, 42) * show, new Color(116, 26, 82) * show);
		Sb.Begin(SpriteSortMode.Deferred, null, null, null, null, null, Main.UIScaleMatrix);
	}

	/// <summary>The device is made ready for bent sheets.</summary>
	private static void Easel(GraphicsDevice d)
	{
		paper ??= new BasicEffect(d) { VertexColorEnabled = true, TextureEnabled = true, World = Matrix.Identity, View = Matrix.Identity };
		var port = d.Viewport;
		paper.Projection = Matrix.CreateOrthographicOffCenter(0, port.Width, port.Height, 0, 0, 1);
		(d.BlendState, d.DepthStencilState, d.RasterizerState) = (BlendState.AlphaBlend, DepthStencilState.None, RasterizerState.CullNone);
	}

	private static void Stripe(GraphicsDevice d, Texture2D t, SamplerState how, int count)
	{
		paper.Texture = t;
		foreach (var pass in paper.CurrentTechnique.Passes)
		{
			pass.Apply();
			d.SamplerStates[0] = how;
			d.DrawUserPrimitives(PrimitiveType.TriangleStrip, mesh, 0, count);
		}
	}

	private static void Slab(GraphicsDevice d, Texture2D t, Vector2 a, Vector2 b, Color left, Color right)
	{
		mesh[0] = new(new Vector3(a.X, a.Y, 0), left, Vector2.Zero);
		mesh[1] = new(new Vector3(a.X, b.Y, 0), left, Vector2.UnitY);
		mesh[2] = new(new Vector3(b.X, a.Y, 0), right, Vector2.UnitX);
		mesh[3] = new(new Vector3(b.X, b.Y, 0), right, Vector2.One);
		Stripe(d, t, SamplerState.PointClamp, 2);
	}
}
