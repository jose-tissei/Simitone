using System;
using FSO.Client;
using FSO.Client.UI.Framework;
using FSO.Common;
using FSO.Common.Rendering.Framework.Model;
using Simitone.Conversations;
using Simitone.HtmlUi;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>
    /// The weather over the lot: drawn above the world and below the panels, and it takes no clicks. It asks for the weather
    /// every frame, so a change shows at once.
    /// </summary>
    internal class WeatherLayer : UIElement
    {
        private readonly Func<Weather?> _weather;
        private readonly WeatherSim _sim = new WeatherSim();
        private readonly HtmlSurface _surface;

        private readonly Func<bool> _magic;
        private float _magicAmount;

        public WeatherLayer(Func<Weather?> weather, Func<bool> magic = null)
        {
            _weather = weather;
            _magic = magic ?? (() => false);
            _surface = new HtmlSurface(this, "sky.none");
        }

        public WeatherSim Sim => _sim;

        public override void Update(UpdateState state)
        {
            base.Update(state);
            var (w, h) = Size();
            _magicAmount = MagicLook.Ease(_magicAmount, _magic(), (float)state.Time.ElapsedGameTime.TotalSeconds);
            _sim.Update((float)state.Time.ElapsedGameTime.TotalSeconds, _weather() ?? Weather.Clear, w, h);
        }

        private static (float, float) Size()
        {
            var scale = Math.Max(0.5f, FSOEnvironment.DPIScaleFactor);
            var view = GameFacade.GraphicsDevice.Viewport;
            return (view.Width / scale, view.Height / scale);
        }

        private static Rgba Color(int r, int g, int b, float alpha) => new Rgba((byte)r, (byte)g, (byte)b, (byte)Math.Round(Math.Max(0, Math.Min(1, alpha)) * 255));

        public override void Draw(UISpriteBatch batch)
        {
            _surface.BeginDraw(batch);
            var (w, h) = Size();

            if (_sim.Dark > 0.005f) _surface.FillRect(0, 0, w, h, Color(6, 12, 30, _sim.Dark), 0);
            if (_sim.Fog > 0.005f)
            {
                // thicker towards the ground, as the haze is: each layer runs to the bottom, so there are no seams between bands
                const int layers = 20;
                var (mr, mg, mb) = MagicLook.Mist(_magicAmount);
                _surface.FillRect(0, 0, w, h, Color(mr, mg, mb, _sim.Fog * 0.3f), 0);
                for (var i = 1; i <= layers; i++)
                    _surface.FillRect(0, h * i / (layers + 1), w, h - h * i / (layers + 1), Color(mr, mg, mb, _sim.Fog * 0.036f), 0);
            }

            foreach (var p in _sim.Particles)
            {
                switch (p.Kind)
                {
                    case ParticleKind.Rain:
                        var (dr, dg, db) = MagicLook.Drop(p.X);
                        _surface.FillRect(p.X, p.Y, p.Size, p.Length, Color(MagicLook.Blend(175, dr, _magicAmount), MagicLook.Blend(200, dg, _magicAmount), MagicLook.Blend(240, db, _magicAmount), p.Alpha), 0);
                        break;
                    case ParticleKind.Hail:
                        _surface.FillRect(p.X, p.Y, p.Size, p.Size, Color(235, 245, 255, p.Alpha), 0);
                        break;
                    default:
                        _surface.FillRect(p.X, p.Y, p.Size, p.Size, Color(255, 255, 255, p.Alpha), 0);
                        break;
                }
            }
            if (_magicAmount > 0.01f) _surface.FillRect(0, 0, w, h, Color(190, 150, 255, _magicAmount * 0.07f), 0);
            if (_sim.Flash > 0.01f) _surface.FillRect(0, 0, w, h, Color(235, 240, 255, _sim.Flash * 0.55f), 0);
        }
    }
}
