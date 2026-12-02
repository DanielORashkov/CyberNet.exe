using SharedGame;

public class SimulationManager : GameManager
{
    public override void StartLocalGame()
    {
        StartGame(new LocalRunner(new GameSimulation(GameplayManager.Instance.GetPlayerStats(), GameplayManager.Instance.GetAssistStats())));
    }
}
