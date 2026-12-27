using UnityEngine;

/// <summary>
/// What the vine trap looks like. While it is cast a red circle opens under the opponent and follows him, and the first sprouts
/// come out. Then the vines shoot up with a flash and flying earth, half of them behind him and half around him, and tug at him
/// as long as they hold him. They tear when he is hit, wither when his time is up, break on his block, and close on nothing
/// if they missed him.
/// Only looks: it follows the trap in the Darklings simulation (VineTrap) and goes away by itself, whatever ended it.
/// </summary>
[DefaultExecutionOrder(130)] // after both fighters are drawn
public class VineView : MonoBehaviour
{
    private const int GrowFrames = 6, FlashFrames = 12, WitherFrames = 16, MissedFrames = 16, WarnFrames = 14;

    private PowerUser _user;
    private VinePower _power;
    private VineTrap _trap;
    private PlayerNetwork _foe;
    private SpriteRenderer _back, _front, _ring, _flash;
    private Sprite[] _backs, _fronts;
    private float _pixel, _time, _ending = -1f, _flashTime = FlashFrames;
    private VinePhase _was = VinePhase.Growing;
    private bool _torn, _inTheAir;

    public VineTrap Trap => _trap;
    /// <summary>For tests: the vines around him, the circle on the floor, and whether it is only going away.</summary>
    public SpriteRenderer Front => _front;
    public SpriteRenderer Ring => _ring;
    public bool Ending => _ending >= 0f;

    public static VineView Spawn(PowerUser owner, VinePower power, VineTrap trap)
    {
        var view = EffectArt.New<VineView>("Vines", owner);
        view._user = owner;
        view._power = power;
        view._trap = trap;
        view._foe = owner.SimPlayer.otherPlayer;
        FighterSkin skin = EffectArt.SkinOf(view._foe);
        view._pixel = EffectArt.PixelOf(skin);
        view._ring = EffectArt.Part(view, "Circle", EffectArt.Ring(), skin, -3);
        view._back = EffectArt.Part(view, "Behind", null, skin, -2);
        view._front = EffectArt.Part(view, "Around", null, skin, 5);
        view._flash = EffectArt.Part(view, "Flash", EffectArt.Star(), skin, 7);
        view.Cut(power.Look);
        view.LateUpdate();
        return view;
    }

    /// <summary>The pictures: the upper row is behind him, the lower one in front.</summary>
    private void Cut(VinePower.Looks looks)
    {
        _backs = new Sprite[looks.pictures];
        _fronts = new Sprite[looks.pictures];
        if (looks.vines == null) return;
        float width = looks.vines.width / (float)looks.pictures, height = looks.vines.height / 2f;
        for (int i = 0; i < looks.pictures; i++)
        {
            _backs[i] = EffectArt.Slice(looks.vines, new Rect(i * width, height, width, height));
            _fronts[i] = EffectArt.Slice(looks.vines, new Rect(i * width, 0f, width, height));
        }
    }

    private void OnDestroy()
    {
        foreach (Sprite[] row in new[] { _backs, _fronts })
            if (row != null)
                foreach (Sprite picture in row)
                    if (picture != null) Destroy(picture);
    }

    private void LateUpdate()
    {
        PlayerNetwork me = _user != null ? _user.SimPlayer : null;
        if (me == null || _foe == null)
        {
            Destroy(gameObject);
            return;
        }
        float frames = FightClock.Main.Frames;
        _time += frames;
        bool casting = me.state == VinesState.Name && me.vines == _trap;
        if (casting && _user.Skin != null) _user.Skin.ShowAction(_power.DisplayName, 0.1f);
        if (_trap.phase != _was)
        {
            _was = _trap.phase;
            _time = 0f;
            ShootUp();
        }
        float last = _power.Look.pictures - 1, picture, alpha = 1f;
        switch (_trap.phase)
        {
            case VinePhase.Growing:
                if (!casting && _ending < 0f) _ending = 0f; // he was hit before it came
                picture = 1.6f * Mathf.Clamp01(me.cast != null && casting ? me.cast.frame / (float)me.cast.windUp : 1f);
                break;
            case VinePhase.Holding:
                bool held = _foe.state == RootedState.Name && _foe.rootedBy == _trap;
                if (!held && _ending < 0f)
                {
                    _ending = 0f;
                    _torn = _foe.state is not ("Idle" or "Taunt" or "GiveUp"); // a hit tears them
                    if (_torn) Pieces(26, 1.6f, 2.4f);
                }
                bool air = held && _foe.position.y > DemonicsPhysics.GROUND_POINT;
                if (_inTheAir && !air && held) // dragged down: he hits the floor
                {
                    PixelBurst.Spawn(_user, new Rect((float)_trap.x - 12f, (float)DemonicsPhysics.GROUND_POINT, 24f, 2f), 18, new Vector2(-2f, 2f), new Vector2(0.6f, 3f), 0.2f, 30f, _pixel);
                    ShockWave.Spawn(_user, (float)_trap.x, 24f, 74f, 14f, _power.Look.glow, -3);
                }
                _inTheAir = air;
                picture = Mathf.Lerp(2f, last, _time / GrowFrames);
                // They pull at him, and let go little by little at the end.
                if (_time > GrowFrames) picture = last - (Mathf.Repeat(_time, 20f) < 10f ? 0f : 1f);
                if (held && _foe.stunFrames < 14) picture = Mathf.Lerp(3f, last, _foe.stunFrames / 14f);
                break;
            case VinePhase.Blocked:
                picture = Mathf.Lerp(2f, 4f, _time / 4f);
                if (_time > 5f && _ending < 0f)
                {
                    _ending = 0f;
                    _torn = true;
                    Pieces(22, 1.4f, 1.8f);
                }
                break;
            default:
                picture = _time < MissedFrames ? Mathf.Lerp(2f, last, _time / GrowFrames) : last;
                if (_time >= MissedFrames && _ending < 0f) _ending = 0f;
                break;
        }
        if (_ending >= 0f)
        {
            _ending += frames * (_torn ? 2.5f : 1f);
            if (_ending >= WitherFrames)
            {
                Destroy(gameObject);
                return;
            }
            float gone = _ending / WitherFrames;
            picture *= 1f - gone; // back into the ground
            alpha = 1f - gone * gone;
        }
        Draw(Mathf.RoundToInt(picture), alpha);
        Flash(frames);
    }

    /// <summary>The moment they come out: earth flies, and if they have him everything stands still with a flash.</summary>
    private void ShootUp()
    {
        float x = (float)_trap.x, floor = (float)DemonicsPhysics.GROUND_POINT;
        PixelBurst.Spawn(_user, new Rect(x - 12f, floor, 24f, 2f), 24, new Vector2(-1.5f, 1.5f), new Vector2(1.2f, 4.2f), 0.2f, 34f, _pixel);
        ShockWave.Spawn(_user, x, 24f, _trap.phase == VinePhase.Holding ? 84f : 56f, 16f, _power.Look.glow, -3);
        if (_trap.phase != VinePhase.Holding) return;
        _flashTime = 0f;
        _flash.transform.position = new Vector3((float)_foe.hurtPosition.x, (float)_foe.hurtPosition.y, 0f);
        if (_power.Look.stageDim > 0f)
            StageDim.Play(gameObject.scene, _power.Look.stageDim, 0.35f, () => _foe.hitstop && _foe.state == RootedState.Name);
    }

    private void Pieces(int count, float side, float up) =>
        PixelBurst.Spawn(_user, new Rect((float)_trap.x - 13f, (float)DemonicsPhysics.GROUND_POINT + 4f, 26f, 24f), count, new Vector2(-side, side), new Vector2(0f, up), 0.16f, 32f, _pixel);

    private void Draw(int picture, float alpha)
    {
        // On the floor where he is: while he is dragged down they are already there.
        float x = _trap.phase == VinePhase.Growing && _ending < 0f ? _foe.DrawnPosition.x : (float)_trap.x;
        var at = new Vector3(x, (float)DemonicsPhysics.GROUND_POINT, 0f);
        picture = Mathf.Clamp(picture, 0, _backs.Length - 1);
        bool sprouted = _trap.phase != VinePhase.Growing || _time > 3f;
        foreach ((SpriteRenderer part, Sprite[] row) in new[] { (_back, _backs), (_front, _fronts) })
        {
            part.enabled = sprouted && row[picture] != null;
            part.sprite = row[picture];
            part.color = new Color(1f, 1f, 1f, alpha);
            part.transform.position = at;
            part.transform.localScale = Vector3.one * _pixel;
        }
        // The circle opens under him, and closes once they are out.
        float open = _trap.phase == VinePhase.Growing ? Mathf.SmoothStep(0.3f, 1f, _time / 8f) : Mathf.Lerp(1.25f, 0.95f, _time / 10f);
        Color glow = _power.Look.glow;
        glow.a = alpha * (_trap.phase == VinePhase.Growing ? 0.95f : Mathf.Lerp(0.9f, 0.45f, _time / WarnFrames));
        _ring.enabled = true;
        _ring.color = glow;
        _ring.transform.position = at + Vector3.up * 0.4f;
        _ring.transform.localScale = new Vector3(40f * open, 9f * open, 1f);
    }

    private void Flash(float frames)
    {
        _flash.enabled = _flashTime < FlashFrames;
        if (!_flash.enabled) return;
        float time = _flashTime / FlashFrames;
        _flash.transform.localScale = Vector3.one * Mathf.Lerp(24f, 44f, Mathf.Sqrt(time));
        _flash.transform.rotation = Quaternion.Euler(0f, 0f, 22f * time);
        Color color = Color.Lerp(Color.white, _power.Look.glow, time * 1.6f);
        color.a = 1f - time * time;
        _flash.color = color;
        _flashTime += frames;
    }
}
