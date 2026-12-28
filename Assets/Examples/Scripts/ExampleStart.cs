using UnityEngine;

namespace CyberNetExamples
{
    public enum ExampleKind { Training, Parry, Boss, Show, Everything }

    /// <summary>
    /// The only thing in an example's scene: press Play and it goes straight into the game's own fight (FightSpace) with this
    /// example on top of it. The game knows nothing about the examples; the parry only answers a
    /// question the fight asks (GroundParentState.Parries).
    /// </summary>
    public class ExampleStart : MonoBehaviour
    {
        [SerializeField] private ExampleKind _example = ExampleKind.Training;
        [Tooltip("Draws a sprite in one plain colour: the flash of a hit (Art/Flash).")]
        [SerializeField] private Material _flash = default;

        private void Start() => ExampleDirector.Play(_example, _flash);
    }
}
