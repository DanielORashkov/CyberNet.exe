using UnityEngine;

/// <summary>
/// What the truck looks like. First only its warning: a red circle on the floor as wide as the truck, blinking faster and
/// faster, with light falling on it from above. It follows the opponent, stops, and the truck comes down into it, nose first, with a trail.
/// It hits the floor with dust, flying pieces and cracks, its nose gives way, it stands there on its nose, then it falls apart into red pieces that rise and are gone.
/// Once it stands it is behind the fighters, so it hides nobody.
/// Only looks: it follows the truck in the Darklings simulation (TruckDrop) and goes away by itself, whatever ended it.
/// </summary>
[DefaultExecutionOrder(130)] // after both fighters are drawn
public class TruckView : MonoBehaviour
{
    private const int FadeFrames = 10, BounceFrames = 14, FlashFrames = 14;

    private PowerUser _user;
    private TruckPower _power;
    private TruckDrop _truck;
    private PlayerNetwork _foe;
    private SpriteRenderer _body, _ring, _beam, _shade, _flash;
    private readonly SpriteRenderer[] _cracks = new SpriteRenderer[6];
    private Sprite _drawing;
    private int _order;
    private float _time, _landed = -1f, _fade, _trail, _pieces, _flashTime = FlashFrames;
    private bool _looksLeft;

    public TruckDrop Truck => _truck;
    /// <summary>For tests: the truck itself and the warning on the floor.</summary>
    public SpriteRenderer Body => _body;
    public SpriteRenderer Warning => _ring;

    public static TruckView Spawn(PowerUser owner, TruckPower power, TruckDrop truck)
    {
        var view = EffectArt.New<TruckView>("Truck", owner);
        view._user = owner;
        view._power = power;
        view._truck = truck;
        view._foe = owner.SimPlayer.otherPlayer;
        view._looksLeft = !owner.FacingRight;
        FighterSkin skin = owner.Skin;
        view._shade = EffectArt.Part(view, "Shade", EffectArt.Ring(), skin, -5);
        view._ring = EffectArt.Part(view, "Warning", EffectArt.Ring(), skin, -4);
        view._beam = EffectArt.Part(view, "Light", EffectArt.Glow(), skin, -4);
        Texture2D drawing = power.Look.truck;
        if (drawing != null) view._drawing = EffectArt.Slice(drawing, new Rect(0, 0, drawing.width, drawing.height));
        view._body = EffectArt.Part(view, "Body", view._drawing, skin, 6);
        view._order = view._body.sortingOrder;
        view._flash = EffectArt.Part(view, "Flash", EffectArt.Star(), skin, 8);
        for (int i = 0; i < view._cracks.Length; i++) view._cracks[i] = EffectArt.Part(view, "Crack", EffectArt.Square(), skin, -3);
        view.LateUpdate();
        return view;
    }

    private void OnDestroy()
    {
        if (_drawing != null) Destroy(_drawing);
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _user != null ? _user.SimPlayer : null;
        // A new round has begun, or it is gone (called off before it fell: only the warning still fades).
        bool over = _truck.phase == TruckPhase.Gone;
        if (me == null || me.truck != _truck || over && (_landed >= 0f || _fade >= FadeFrames))
        {
            Destroy(gameObject);
            return;
        }
        float frames = FightClock.Main.Frames;
        _time += frames;
        if (over) _fade += frames;
        switch (_truck.phase)
        {
            case TruckPhase.Falling: Fall(frames); break;
            case TruckPhase.Landed: Stand(frames); break;
            case TruckPhase.Leaving: Leave(frames); break;
        }
        Warn();
        Flash(frames);
    }

    /// <summary>Where it will land, from the first moment on.</summary>
    private void Warn()
    {
        bool shown = _truck.phase is TruckPhase.Warning or TruckPhase.Falling || _truck.phase == TruckPhase.Gone && _landed < 0f;
        _ring.enabled = _beam.enabled = _shade.enabled = shown;
        if (!shown) return;
        float width = _power.Move.width, floor = (float)DemonicsPhysics.GROUND_POINT, x = (float)_truck.x;
        bool falls = _truck.phase == TruckPhase.Falling;
        float near = falls ? _truck.frame / (float)_power.Move.fall : 0f, left = 1f - _fade / FadeFrames;
        float open = falls ? 1f : Mathf.SmoothStep(0.45f, 1f, _time / 10f);
        // It blinks, faster while the truck falls.
        bool lit = Mathf.Repeat(_time, falls ? 5f : 9f) < (falls ? 3f : 6f);
        Color glow = _power.Look.glow;
        glow.a = left * (lit ? 1f : 0.45f);
        _ring.color = glow;
        _ring.transform.position = new Vector3(x, floor + 0.4f, 0f);
        _ring.transform.localScale = new Vector3(width * open, 10f * open, 1f);
        _shade.color = new Color(0f, 0f, 0.03f, left * Mathf.Lerp(0.25f, 0.9f, near));
        _shade.transform.position = _ring.transform.position;
        _shade.transform.localScale = new Vector3(width * Mathf.Lerp(0.4f, 1f, near), 9f * Mathf.Lerp(0.4f, 1f, near), 1f);
        // The light: a tall glow standing on the circle.
        glow.a = left * Mathf.Lerp(0.3f, 0.12f, near);
        _beam.color = glow;
        _beam.transform.position = new Vector3(x, floor + _power.Move.height / 2f, 0f);
        _beam.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
        _beam.transform.localScale = new Vector3(_power.Move.height, width * 1.1f * open, 1f);
    }

    private void Fall(float frames)
    {
        Place(1f, 1f);
        _trail += frames;
        if (_trail < 2f) return;
        _trail = 0f;
        Color glow = _power.Look.glow;
        glow.a = 0.4f;
        Afterimage.Spawn(_body, glow, 0.16f);
    }

    private void Stand(float frames)
    {
        if (_landed < 0f) Crash();
        _landed += frames;
        // The nose gives way: flat, up again, and still.
        float time = _landed / BounceFrames, bounce = time >= 1f ? 0f : Mathf.Cos(time * Mathf.PI * 2.5f) * (1f - time);
        Place(1f + 0.12f * bounce, 1f - 0.24f * bounce);
        if (GameSimulation.Hitstop <= 0) _body.sortingOrder = _order - 9; // behind both fighters
        Cracks(1f);
    }

    private void Leave(float frames)
    {
        if (_landed < 0f) Crash();
        float gone = Mathf.Clamp01(_truck.frame / (float)Mathf.Max(1, _power.Move.stays.y));
        Place(1f, 1f);
        _body.sortingOrder = _order - 9;
        _body.color = Color.Lerp(Color.white, new Color(1f, 0.35f, 0.3f, 0f), gone);
        Cracks(1f - gone);
        _pieces += frames;
        if (_pieces < 3f || gone > 0.8f) return;
        _pieces = 0f;
        TruckMove move = _power.Move;
        PixelBurst.Spawn(_user, new Rect((float)_truck.x - move.width * 0.45f, (float)DemonicsPhysics.GROUND_POINT + 2f, move.width * 0.9f, Length * 0.85f),
            9, new Vector2(-0.3f, 0.3f), new Vector2(0.4f, 1.3f), -0.02f, 24f, Pixel, -8);
    }

    private void Crash()
    {
        _landed = 0f;
        TruckMove move = _power.Move;
        float x = (float)_truck.x, floor = (float)DemonicsPhysics.GROUND_POINT, half = move.width / 2f;
        foreach (int side in new[] { -1, 1 })
        {
            PixelBurst.Spawn(_user, new Rect(x + side * half - 5f, floor, 10f, 4f), 22, new Vector2(side * 0.4f, side * 3.4f), new Vector2(0.6f, 4f), 0.19f, 44f, Pixel);
            PixelBurst.Spawn(_user, new Rect(x + side * half - 4f, floor + 4f, 8f, 14f), 10, new Vector2(side * 0.3f, side * 1.6f), new Vector2(1.5f, 5.5f), 0.17f, 52f, Pixel);
            _user.SimPlayer.SetParticle("Dash", new DemonVector2((DemonFloat)(x + side * half), DemonicsPhysics.GROUND_POINT), new Vector2(-90, -90 * side));
        }
        ShockWave.Spawn(_user, x, move.width * 0.8f, move.width * 3.2f, 24f, _power.Look.glow, 7);
        ShockWave.Spawn(_user, x, move.width * 0.5f, move.width * 2.1f, 30f, _power.Look.glow, -3);
        for (int i = 0; i < _cracks.Length; i++)
        {
            // Under it, to both sides, a little jagged.
            float along = (i - (_cracks.Length - 1) / 2f) / _cracks.Length * move.width * 1.7f;
            _cracks[i].transform.position = new Vector3(x + along, floor - 1.6f - (i % 2) * 1.8f, 0f);
            _cracks[i].transform.localScale = new Vector3(move.width * 0.24f, Pixel, 1f);
            _cracks[i].transform.rotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 9f : -13f);
        }
        if (!_truck.hit) return;
        _flashTime = 0f;
        _flash.transform.position = new Vector3((float)_foe.position.x, floor + 14f, 0f);
        if (_power.Look.stageDim > 0f) StageDim.Play(gameObject.scene, _power.Look.stageDim, 0.45f, () => _foe.hitstop);
    }

    private void Cracks(float alpha)
    {
        Color color = _power.Look.glow;
        color.a = 0.85f * alpha;
        foreach (SpriteRenderer crack in _cracks)
        {
            crack.enabled = true;
            crack.color = color;
        }
    }

    /// <summary>The size of one of the drawing's pixels: on its nose it is as wide (wheels to roof) as it hits, so it never hits further than it looks.</summary>
    private float Pixel => _drawing != null ? _power.Move.width / _drawing.rect.height : 1f;

    /// <summary>From the nose on the floor to the back end up in the air, in battle units.</summary>
    private float Length => _drawing != null ? Pixel * _drawing.rect.width : _power.Move.tall;

    /// <summary>Its nose on the point the simulation says. The drawing looks to the side, so it is turned by a quarter.</summary>
    private void Place(float wide, float tall)
    {
        _body.enabled = _drawing != null;
        _body.flipX = _looksLeft;
        _body.transform.position = new Vector3((float)_truck.x + (_looksLeft ? 0.5f : -0.5f) * _power.Move.width * wide,
            (float)(DemonicsPhysics.GROUND_POINT + _truck.height) + Length * tall / 2f, 0f); // the middle of its wheels
        _body.transform.rotation = Quaternion.Euler(0f, 0f, _looksLeft ? 90f : -90f);
        _body.transform.localScale = new Vector3(Pixel * tall, Pixel * wide, 1f);
    }

    private void Flash(float frames)
    {
        _flash.enabled = _flashTime < FlashFrames;
        if (!_flash.enabled) return;
        float time = _flashTime / FlashFrames;
        _flash.transform.localScale = Vector3.one * Mathf.Lerp(40f, 74f, Mathf.Sqrt(time));
        _flash.transform.rotation = Quaternion.Euler(0f, 0f, 22f * time);
        Color color = Color.Lerp(Color.white, _power.Look.glow, time * 1.6f);
        color.a = 1f - time * time;
        _flash.color = color;
        _flashTime += frames;
    }
}
