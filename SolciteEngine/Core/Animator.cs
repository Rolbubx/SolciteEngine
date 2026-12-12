using OpenTK.Mathematics;

namespace SolciteEngine.Core;

/// <summary>
/// Plays the animation clips of an imported model on one <see cref="GameObject"/> (<c>Self.Animator</c>), with a short
/// cross-fade between clips. Null on objects whose model has no animation.
/// </summary>
/// <example>
/// <code>
/// public override void OnStart() =&gt; Self.Animator?.Play("Idle");
/// public override void OnUpdate(float dt) { if (moving) Self.Animator?.Play("Run"); else Self.Animator?.Play("Idle"); }
/// </code>
/// </example>
public sealed class Animator
{
    private readonly Model _model;
    private readonly Skeleton _skeleton;

    private AnimationClip? _clip, _fromClip;
    private float _time, _fromTime, _fade, _fadeLength;
    private bool _loop, _fromLoop;

    private readonly Vector3[] _position, _scale, _fromPosition, _fromScale;
    private readonly Quaternion[] _rotation, _fromRotation;
    private readonly Matrix4[] _global;

    internal Matrix4[] Bones { get; }

    internal Animator(Model model)
    {
        _model = model;
        _skeleton = model.Skeleton ?? throw new ArgumentException("The model has no skeleton.", nameof(model));
        int n = _skeleton.NodeCount;
        _position = new Vector3[n]; _scale = new Vector3[n]; _rotation = new Quaternion[n];
        _fromPosition = new Vector3[n]; _fromScale = new Vector3[n]; _fromRotation = new Quaternion[n];
        _global = new Matrix4[n];
        Bones = new Matrix4[_skeleton.BoneCount];
        Evaluate();   // bind pose until something plays
    }

    /// <summary>The names of the clips the model came with.</summary>
    public IEnumerable<string> Clips => _model.Clips.Select(c => c.Name);

    /// <summary>The clip being played (or held at its last frame), null after <see cref="Stop"/>.</summary>
    public string? Current => _clip?.Name;

    /// <summary>True while a clip is advancing (a clip that is not looping stops at its end).</summary>
    public bool IsPlaying { get; private set; }

    /// <summary>Playback speed: 1 = normal, 2 = twice as fast, 0 = paused, negative = backwards.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Position in the current clip, in seconds.</summary>
    public float Time
    {
        get => _time;
        set { _time = Math.Clamp(value, 0f, _clip?.Duration ?? 0f); Evaluate(); }
    }

    /// <summary>Length of the current clip, in seconds (0 if none).</summary>
    public float Duration => _clip?.Duration ?? 0f;

    /// <summary>Finds a clip by name: exact (any case), then the part after a '|' (FBX calls them "Armature|Walk"), then a substring.</summary>
    public AnimationClip? Find(string name)
    {
        var clips = _model.Clips;
        return clips.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
               ?? clips.FirstOrDefault(c => c.Name.EndsWith("|" + name, StringComparison.OrdinalIgnoreCase))
               ?? clips.FirstOrDefault(c => c.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Starts <paramref name="clip"/>, blending from what is playing over <paramref name="fadeSeconds"/>. Does nothing if
    /// that clip is already playing. Returns false (and logs nothing) if the model has no such clip.
    /// </summary>
    public bool Play(string clip, bool loop = true, float fadeSeconds = 0.2f)
    {
        var next = Find(clip);
        if (next == null) return false;
        if (next == _clip && IsPlaying) { _loop = loop; return true; }

        if (_clip != null && fadeSeconds > 0f)
        {
            _fromClip = _clip; _fromTime = _time; _fromLoop = _loop;
            _fade = 0f; _fadeLength = fadeSeconds;
        }
        else
        {
            _fromClip = null;
        }
        _clip = next;
        _time = Speed < 0 ? next.Duration : 0f;
        _loop = loop;
        IsPlaying = true;
        Evaluate();
        return true;
    }

    /// <summary>Stops and goes back to the model's bind pose.</summary>
    public void Stop()
    {
        _clip = _fromClip = null;
        IsPlaying = false;
        Evaluate();
    }

    internal void Update(float deltaTime)
    {
        if (_clip == null || !IsPlaying) return;

        _time = Advance(_clip, _time, deltaTime * Speed, _loop, out bool ended);
        if (_fromClip != null)
        {
            _fromTime = Advance(_fromClip, _fromTime, deltaTime * Speed, _fromLoop, out _);
            _fade += deltaTime;
            if (_fade >= _fadeLength) _fromClip = null;
        }
        if (ended) IsPlaying = false;
        Evaluate();
    }

    private static float Advance(AnimationClip clip, float time, float delta, bool loop, out bool ended)
    {
        ended = false;
        time += delta;
        float length = clip.Duration;
        if (length <= 0f) return 0f;
        if (loop) { time %= length; return time < 0 ? time + length : time; }
        if (time >= length) { ended = delta > 0; return length; }
        if (time <= 0f) { ended = delta < 0; return 0f; }
        return time;
    }

    private void Sample(AnimationClip? clip, float time, Vector3[] position, Quaternion[] rotation, Vector3[] scale)
    {
        Array.Copy(_skeleton.BindPosition, position, position.Length);
        Array.Copy(_skeleton.BindRotation, rotation, rotation.Length);
        Array.Copy(_skeleton.BindScale, scale, scale.Length);
        if (clip == null) return;
        foreach (var track in clip.Tracks)
        {
            int node = track.Node;
            position[node] = track.SamplePosition(time, position[node]);
            rotation[node] = track.SampleRotation(time, rotation[node]);
            scale[node] = track.SampleScale(time, scale[node]);
        }
    }

    private void Evaluate()
    {
        Sample(_clip, _time, _position, _rotation, _scale);
        if (_fromClip != null)
        {
            Sample(_fromClip, _fromTime, _fromPosition, _fromRotation, _fromScale);
            float w = Math.Clamp(_fade / _fadeLength, 0f, 1f);
            for (int i = 0; i < _position.Length; i++)
            {
                _position[i] = Vector3.Lerp(_fromPosition[i], _position[i], w);
                _scale[i] = Vector3.Lerp(_fromScale[i], _scale[i], w);
                _rotation[i] = Quaternion.Slerp(_fromRotation[i], _rotation[i], w);
            }
        }

        var parents = _skeleton.Parents;
        for (int i = 0; i < _global.Length; i++)
        {
            var local = Skeleton.Compose(_position[i], _rotation[i], _scale[i]);
            _global[i] = parents[i] < 0 ? local : local * _global[parents[i]];
        }
        for (int b = 0; b < Bones.Length; b++)
            Bones[b] = _skeleton.BoneOffsets[b] * _global[_skeleton.BoneNodes[b]];
    }
}
