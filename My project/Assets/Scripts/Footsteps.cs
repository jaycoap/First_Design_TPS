using UnityEngine.SceneManagement;

/// <summary>지금 밟고 있는 땅의 발소리. 장소마다 바닥이 다르다.</summary>
public static class Footsteps
{
    public static Sfx Ground
    {
        get
        {
            var level = PlanetLevel.Current;
            if (level == null) return SceneManager.GetActiveScene().name == "Chapter3Scene" ? Sfx.StepRock : Sfx.StepMetal;
            switch (level.info.key)
            {
                case "verdia": return Sfx.StepGrass;
                case "rubra": return Sfx.StepRock;
                case "glacia": return Sfx.StepIce;
                default: return Sfx.StepMetal;
            }
        }
    }
}
