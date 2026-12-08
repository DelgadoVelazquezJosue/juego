using UnityEngine;

/// <summary>
/// The training of chapter 1 in the dojo's courtyard (decision P51, spec §5): five prompts in order (move, light
/// attack, heavy attack, block, dodge), each done when the player does its action (TutorialPrompt shows them). Every
/// control works from the start (spec §2: nothing is locked); the prompts only give the practice an order. When the
/// fifth is done it plays T1 (Completion), which opens the courtyard's gate. A new attempt of its chapter (its start,
/// a death, Reiniciar capítulo) starts the training again with the gate shut; any other chapter hides it.
/// DojoLevelBuilder places it in the Dojo scene.
/// </summary>
public class DojoTraining : MonoBehaviour
{
    /// <summary>The prompts, in order (Q dodges: Space is the jump).</summary>
    public static readonly string[] Prompts =
    {
        "WASD — Moverse", "J — Ataque ligero", "K — Ataque fuerte", "L — Bloquear", "Q con dirección — Esquivar",
    };

    /// <summary>Metres walked that complete the first prompt.</summary>
    public const float MoveDistance = 1.5f;

    [Tooltip("Index of the chapter (StoryDirector.Chapters) the training belongs to.")]
    public int Chapter;

    [Tooltip("T1: played when the five prompts are done.")]
    public StorySequence Completion;

    [Tooltip("The closed gate of the courtyard: shut again on each new attempt (T1 opens it).")]
    public GameObject Gate;

    /// <summary>The prompt being practised (0 to 4), or 5 when all are done.</summary>
    public int Step { get; private set; } = Prompts.Length;

    private bool _active;
    private float _walked;
    private Vector3 _last;
    private StoryDirector _director;
    private PlayerMovement _player;

    private void OnEnable() => Subscribe();

    private void Start()
    {
        Subscribe(); // the director may wake after this scenery scene
        if (_director != null && _director.Index == Chapter) Begin();
    }

    private void OnDisable()
    {
        if (_director != null) _director.ChapterBegan -= OnChapterBegan;
        _director = null;
        if (_player != null) _player.StateChanged -= OnStateChanged;
        _player = null;
        if (_active) TutorialPrompt.Hide();
        _active = false;
    }

    private void Subscribe()
    {
        if (_director != null || StoryDirector.Instance == null) return;
        _director = StoryDirector.Instance;
        _director.ChapterBegan += OnChapterBegan;
    }

    private void OnChapterBegan(int chapter)
    {
        if (chapter == Chapter) Begin();
        else if (_active)
        {
            _active = false;
            TutorialPrompt.Hide();
        }
    }

    private void Begin()
    {
        if (_player == null && Player.Instance != null)
        {
            _player = Player.Instance.GetComponent<PlayerMovement>();
            if (_player != null) _player.StateChanged += OnStateChanged;
        }
        if (_player == null) return;
        if (Gate != null) Gate.SetActive(true);
        _active = true;
        Step = 0;
        _walked = 0f;
        _last = _player.transform.position;
        TutorialPrompt.Show(Prompts[0]);
    }

    private void Update()
    {
        if (!_active || Step != 0 || _player == null) return;
        Vector3 p = _player.transform.position;
        float step = new Vector2(p.x - _last.x, p.z - _last.z).magnitude;
        if (!GamePause.CinematicLock && step < 1f) _walked += step; // a teleport (a respawn) is not walking
        _last = p;
        if (_walked >= MoveDistance) Advance();
    }

    private void OnStateChanged(PlayerState state)
    {
        if (!_active || _player == null) return;
        PlayerState wanted = Step switch
        {
            1 => _player.LightAttackState,
            2 => _player.HeavyAttackState,
            3 => _player.BlockState,
            4 => _player.DodgeState,
            _ => null
        };
        if (wanted != null && state == wanted) Advance();
    }

    private void Advance()
    {
        Step++;
        if (Step < Prompts.Length)
        {
            TutorialPrompt.Show(Prompts[Step]);
            return;
        }
        _active = false;
        TutorialPrompt.Hide();
        if (Completion != null) Completion.Begin();
    }
}
