using System;
using System.Linq;
using FSO.Client;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Client.UI.Model;
using FSO.Common;
using FSO.Common.Rendering.Framework;
using FSO.Common.Rendering.Framework.Camera;
using FSO.Common.Rendering.Framework.IO;
using FSO.Common.Rendering.Framework.Model;
using FSO.Common.Utils;
using FSO.HIT;
using FSO.SimAntics;
using FSO.SimAntics.NetPlay.Model.Commands;
using FSO.Vitaboy;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Simitone.Client.Hooks;
using Simitone.Conversations;

namespace Simitone.Mods.Pie
{
    /// <summary>
    /// The pie menu. It takes every click while open: on a slot it opens, goes back or sends the interaction; anywhere
    /// else, with the right button or with Esc, it closes (PIE-03).
    /// </summary>
    public class PieMenu : PageElement
    {
        private readonly PieRequest _request;
        private readonly ModContext _context;
        private readonly PieTree _tree;
        private readonly PiePainter _painter;
        private PieLayout _layout;
        private int? _hovered;
        private bool _pressed, _rightWasDown = true;
        private UIImage _background;
        private float _grow;

        private SimAvatar _head;
        private _3DTargetScene _headScene;
        private BasicCamera _headCamera;
        private Vector2 _headTarget, _headLook;

        public override bool PausesGame => false;

        public PieMenu(PieRequest request, ModContext context)
        {
            _request = request;
            _context = context;
            _tree = new PieTree(request.Menu);
            _painter = new PiePainter(this);
            Arrange();
        }

        public override void Attach()
        {
            if (FSOEnvironment.UIZoomFactor > 1.33f) ScaleX = ScaleY = FSOEnvironment.UIZoomFactor * 0.75f;
            Position = _request.ScreenPoint.ToVector2() / FSOEnvironment.DPIScaleFactor;

            _background = new UIImage(TextureGenerator.GetPieBG(GameFacade.GraphicsDevice));
            _background.SetSize(2, 2);
            _background.Position = new Vector2(-1, -1);
            Add(_background);
            CreateHead((VMAvatar)_request.Caller);
            ListenForMouse(new Rectangle(-10000, -10000, 20000, 20000), (type, state) => _context.Run(() => OnMouse(type, state)));

            HITVM.Get().PlaySoundEvent(UISounds.PieMenuAppear);
            base.Attach();
        }

        public override void Detach()
        {
            base.Detach();
            if (_headScene == null) return;
            GameFacade.Scenes.RemoveExternal(_headScene);
            _headScene.Target.Dispose();
            _headScene = null;
        }

        private static string Label(PieNode node) => PieStyle.ShortLabel(node.Name);

        private void Arrange()
        {
            var widths = _tree.Current.Children.Select(c => _painter.SlotWidth(Label(c), c.IsCategory)).ToList();
            var back = _tree.Current.Parent == null ? (float?)null : _painter.SlotWidth(PieStyle.CleanLabel(_tree.Current.Name), false);
            _layout = new PieLayout(widths, back);
            _hovered = null;
        }

        private Vector2 Local(UpdateState state) =>
            (state.MouseState.Position.ToVector2() / FSOEnvironment.DPIScaleFactor - Position) / new Vector2(ScaleX, ScaleY);

        private void OnMouse(UIMouseEventType type, UpdateState state)
        {
            if (!Visible) return;
            if (type == UIMouseEventType.MouseDown) _pressed = true;
            // a release without a press here is the end of the click that opened the menu
            else if (type == UIMouseEventType.MouseUp && _pressed)
            {
                _pressed = false;
                var at = Local(state);
                Click(_layout.HitTest(at.X, at.Y, _hovered));
            }
        }

        private void Click(int? slot)
        {
            switch (_tree.Click(slot, out var chosen))
            {
                case PieClick.Opened:
                case PieClick.Backed:
                    HITVM.Get().PlaySoundEvent(UISounds.PieMenuSelect);
                    Arrange();
                    break;
                case PieClick.Selected:
                    HITVM.Get().PlaySoundEvent(UISounds.PieMenuSelect);
                    Send(chosen);
                    HITVM.Get().PlaySoundEvent(UISounds.QueueAdd);
                    _request.LotControl.Queue.PieMenuClickPos = Position;
                    Close();
                    break;
                default:
                    Close();
                    break;
            }
        }

        private void Close() => _context.Pages.Close(this);

        private void Send(VMPieMenuInteraction chosen)
        {
            var lot = _request.LotControl;
            var target = _request.Target;
            if (target == lot.GotoObject)
                lot.vm.SendCommand(new VMNetGotoCmd
                {
                    Interaction = chosen.ID,
                    Param0 = chosen.Param0,
                    ActorUID = _request.Caller.PersistID,
                    x = target.Position.x,
                    y = target.Position.y,
                    level = target.Position.Level
                });
            else
                lot.vm.SendCommand(new VMNetInteractionCmd
                {
                    Interaction = chosen.ID,
                    ActorUID = _request.Caller.PersistID,
                    CalleeID = target.ObjectID,
                    Param0 = chosen.Param0,
                    Global = chosen.Global
                });
        }

        public override void Update(UpdateState state)
        {
            base.Update(state);
            if (Visible) _context.Run(() => Step(state));
        }

        private void Step(UpdateState state)
        {
            var right = state.MouseState.RightButton == ButtonState.Pressed;
            var cancelled = (right && !_rightWasDown) || state.NewKeys.Contains(Keys.Escape) || !_request.LotControl.LiveMode;
            _rightWasDown = right;
            if (cancelled)
            {
                Close();
                return;
            }

            var at = Local(state);
            var over = _layout.HitTest(at.X, at.Y, _hovered);
            if (over != _hovered)
            {
                _hovered = over;
                if (over != null)
                {
                    var shape = _layout.Shape(over.Value, false);
                    _headTarget = new Vector2(shape.X + shape.W / 2, shape.Y + shape.H / 2);
                    HITVM.Get().PlaySoundEvent(UISounds.PieMenuHighlight);
                }
                else _headTarget = Vector2.Zero;
            }

            if (_grow < 1)
            {
                _grow = Math.Min(1, _grow + 2f / FSOEnvironment.RefreshRate);
                _headCamera.Zoom = _grow * 5.12f;
                _background.SetSize(_grow * 200, _grow * 200);
                _background.Position = new Vector2(_grow * -100);
            }
            TurnHead(state.MouseState.Position.ToVector2());
        }

        // the head looks towards the pointer's slot
        private void CreateHead(VMAvatar sim)
        {
            var scale = ScaleX * FSOEnvironment.DPIScaleFactor;
            _head = new SimAvatar(sim.Avatar);
            _head.StripAllButHead();
            _headCamera = new BasicCamera(GameFacade.GraphicsDevice, new Vector3(0, 7, -17), Vector3.Zero, Vector3.Up);
            var bone = _head.Skeleton.GetBone("HEAD").AbsolutePosition;
            _headCamera.Position = new Vector3(0, bone.Y, 12.5f);
            _headCamera.Target = bone;
            _headScene = new _3DTargetScene(GameFacade.GraphicsDevice, _headCamera, new Point((int)(200 * scale)), 8);
            _headScene.ID = "PieMenuHead";
            _head.Scene = _headScene;
            _head.Scale = Vector3.One;
            _headCamera.Zoom = 0;
            _headCamera.ProjectionOrigin = new Vector2(100, 100);
            _headScene.Add(_head);
            GameFacade.Scenes.AddExternal(_headScene);
        }

        private void TurnHead(Vector2 pointer)
        {
            _headLook = Vector2.Lerp(_headLook, _headTarget, 0.125f * (60f / FSOEnvironment.RefreshRate));
            var turn = Microsoft.Xna.Framework.Matrix.CreateRotationY((float)Math.Atan(-_headLook.X / 100)) * Microsoft.Xna.Framework.Matrix.CreateRotationX((float)Math.Atan(-_headLook.Y / 100));
            _headCamera.Position = new Vector3(0, 5.2f, 0) + Vector3.Transform(new Vector3(0, 0, 13.5f), turn);
        }

        /// <summary>The bubbles as "label@x,y" in window pixels, a "+" marking the ones that open; for the e2e tests.</summary>
        public string TestDescribe()
        {
            var slots = Enumerable.Range(0, _layout.Count).ToList();
            if (_layout.HasBack) slots.Add(PieLayout.Back);
            return string.Join(";", slots.Select(slot =>
            {
                var back = slot == PieLayout.Back;
                var node = back ? _tree.Current : _tree.Current.Children[slot];
                var shape = _layout.Shape(slot, false);
                var at = (Position + new Vector2(shape.X + shape.W / 2, shape.Y + shape.H / 2) * new Vector2(ScaleX, ScaleY)) * FSOEnvironment.DPIScaleFactor;
                return (back ? "back" : Label(node) + (node.IsCategory ? "+" : "")) + "@" + (int)at.X + "," + (int)at.Y;
            }));
        }

        public override void PreDraw(UISpriteBatch batch)
        {
            if (Visible) _headScene?.Draw(GameFacade.GraphicsDevice);
            base.PreDraw(batch);
        }

        public override void Draw(UISpriteBatch batch)
        {
            if (!Visible) return;
            base.Draw(batch);
            _context.Run(() => Paint(batch));
        }

        private void Paint(UISpriteBatch batch)
        {
            _painter.Begin(batch);
            _painter.Orbit(_layout.RingRadiusY);
            var top = _tree.Current.Parent == null;
            if (top && _headScene != null)
                DrawLocalTexture(batch, _headScene.Target, null, new Vector2(-100, -100), new Vector2(200f / _headScene.Target.Width));
            if (top) _painter.HeadRings();

            for (var i = 0; i < _layout.Count; i++)
                if (i != _hovered) PaintSlot(i, false);
            if (_layout.HasBack && _hovered != PieLayout.Back) PaintSlot(PieLayout.Back, false);
            if (_hovered == null) return;
            PaintSlot(_hovered.Value, true); // on top of its neighbours

            if (_hovered == PieLayout.Back) return;
            var node = _tree.Current.Children[_hovered.Value];
            var tip = PieStyle.Tooltip(node.IsCategory ? PieStyle.CleanLabel(node.Name) + "..." : node.Name,
                _request.Target is VMAvatar other ? other.Name : "");
            if (!string.IsNullOrEmpty(tip)) _painter.Tooltip(tip, _layout.Shape(_hovered.Value, true));
        }

        private void PaintSlot(int slot, bool hover)
        {
            var back = slot == PieLayout.Back;
            var node = back ? _tree.Current : _tree.Current.Children[slot];
            _painter.Slot(_layout.Shape(slot, hover),
                back ? PieStyle.CleanLabel(node.Name) : Label(node),
                back ? "left" : PieStyle.IconFor(node.Name),
                hover, !back && node.IsCategory, !back && node.Highlight);
        }
    }
}
