using UnityEngine;

/// <summary>
/// One chapter of Dorian's journey (decision P51): the scenery scenes it needs loaded, the ChapterStart where the
/// player begins (and reappears after a death), his age, the look of the valley, the weapon he starts with and the
/// narration that opens it. The StoryDirector of the Viaje scene plays the chapters in order; a chapter whose
/// scenes are not in the build yet is skipped. StorySetup creates them in Assets/Data/Story.
/// </summary>
[CreateAssetMenu(fileName = "Capitulo", menuName = "WarriorWoke/Chapter")]
public class ChapterData : ScriptableObject
{
    public string Title = "";

    [Tooltip("Scenery scenes (Build Settings names) loaded additively during the chapter.")]
    public string[] Scenes = new string[0];

    [Tooltip("Id of the ChapterStart where the chapter begins.")]
    public string StartPoint = "";

    [Tooltip("Dorian's age in the chapter (null: the adult, untinted).")]
    public AgeProfile Age;

    public EnvironmentState State;

    [Tooltip("The weapon the chapter starts with, again after each death (null: unarmed).")]
    public WeaponData StartWeapon;

    public NarrationLine[] Intro = new NarrationLine[0];

    [Tooltip("The level's ambience loop (P52), played by the MusicDirector while the chapter lasts (null: none).")]
    public AudioClip Ambience;

    [Tooltip("The line under the title on the loading screen (2026-11-18).")]
    [TextArea] public string LoadingTip = "";
}
