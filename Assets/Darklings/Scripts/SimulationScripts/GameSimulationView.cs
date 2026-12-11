using Demonics.Manager;
using SharedGame;
using System;
using System.Collections.Generic;
using UnityEngine;

public class GameSimulationView : MonoBehaviour, IGameView
{
    [SerializeField] private Player _player = default;
    [SerializeField] private TrainingMenu _trainingMenu = default;
    private Player[] playerViews = Array.Empty<Player>();
    private GameManager gameManager => GameManager.Instance;


    private void SetGame(GameSimulation gs)
    {
        var playersGss = GameSimulation._players;
        playerViews = new Player[playersGss.Length];
        playerViews[0] = Instantiate(_player);
        playerViews[1] = Instantiate(_player);
        GameplayManager.Instance.InitializePlayers(playerViews[0].gameObject, playerViews[1].gameObject);
    }

    public void UpdateGameView(IGameRunner runner)
    {
        GameSimulation game = (GameSimulation)runner.Game;
        GameInfo gameInfo = runner.GameInfo;
        var playersGss = GameSimulation._players;
        if (playerViews.Length != playersGss.Length)
            SetGame(game);
        if (GameSimulation.Start)
        {
            GameplayManager.Instance.SetupGame();
            GameSimulation.Start = false;
        }
        GameplayManager.Instance.SetCountdown(GameSimulation.Timer);
        for (int i = 0; i < playersGss.Length; ++i)
        {
            playerViews[i].PlayerSimulation.Simulate(playersGss[i], gameInfo.players[i]);
            UpdateEffects(i, playersGss[i].effects);
            UpdateProjectiles(i, playersGss[i].projectiles);
            UpdateAssists(i, playersGss[i].shadow);
            if (SceneSettings.IsTrainingMode)
            {
                _trainingMenu.SetState(i, playersGss[i].state);
                _trainingMenu.FramedataValue(i, playersGss[i].resultAttack);
            }
        }
    }

    private void OnEnable() => GameManager.AfterFrame += AfterFrame;
    private void OnDisable() => GameManager.AfterFrame -= AfterFrame;

    /// <summary>CyberNet: what has to see every fight frame, also when several of them run before the next drawn one.</summary>
    private void AfterFrame()
    {
        var playersGss = GameSimulation._players;
        if (playerViews.Length != playersGss.Length)
            return;
        for (int i = 0; i < playersGss.Length; ++i)
        {
            playerViews[i].PlayerSimulation.AfterFrame(playersGss[i]);
            if (SceneSettings.IsTrainingMode && !playersGss[i].hitstop)
                _trainingMenu.FramedataMeterValue(i, playersGss[i].framedataEnum);
        }
        if (SceneSettings.IsTrainingMode)
        {
            if (!playersGss[0].hitstop && !playersGss[1].hitstop)
                _trainingMenu.FramedataMeterRun();
        }
    }
    private void UpdateEffects(int index, EffectNetwork[] effects)
    {
        for (int i = 0; i < effects.Length; i++)
        {
            List<GameObject> effectObjects = ObjectPoolingManager.Instance.GetPool(index, effects[i].name);
            if (effectObjects.Count > 0)
            {
                for (int j = 0; j < effectObjects.Count; j++)
                {
                    effectObjects[j].SetActive(effects[i].effectGroups[j].active);
                    if (!effectObjects[j].activeSelf)
                    {
                        if (effectObjects[j].TryGetComponent(out PlayerGhost playerGhost))
                        {
                            playerGhost.SetSprite(playerViews[index].PlayerAnimator.GetCurrentSprite());
                        }
                    }
                    else
                    {
                        effectObjects[j].transform.position = new Vector2((float)effects[i].effectGroups[j].position.x, (float)effects[i].effectGroups[j].position.y);
                        effectObjects[j].GetComponent<SpriteRenderer>().flipX = effects[i].effectGroups[j].flip;
                        if (!effectObjects[j].TryGetComponent(out PlayerGhost playerGhost))
                        {
                            effectObjects[j].GetComponent<DemonicsAnimator>().SetAnimation("Idle", effects[i].effectGroups[j].animationFrames);
                        }
                    }
                }
            }
        }
    }

    public static void UpdateParticles(int index, EffectNetwork particle, DemonVector2 position, Vector3 flip = default)
    {
        List<GameObject> particlesObjects = ObjectPoolingManager.Instance.GetParticlePool(index, particle.name);
        if (particlesObjects.Count > 0)
        {
            for (int i = 0; i < particlesObjects.Count; i++)
            {
                if (!particlesObjects[i].activeSelf)
                {
                    particlesObjects[i].SetActive(true);
                    particlesObjects[i].transform.position = new Vector2((float)position.x, (float)position.y);
                    if (flip != default)
                        particlesObjects[i].transform.localRotation = Quaternion.Euler(flip.x, flip.y, flip.z);
                    return;
                }
            }
        }
    }
    private void UpdateProjectiles(int index, ProjectileNetwork[] projectiles)
    {
        for (int i = 0; i < projectiles.Length; i++)
        {
            List<GameObject> projectileObjects = ObjectPoolingManager.Instance.GetProjectilePool(index, projectiles[i].name);
            if (projectileObjects.Count > 0)
            {
                for (int j = 0; j < projectileObjects.Count; j++)
                {
                    projectileObjects[j].SetActive(projectiles[i].active);
                    if (projectiles[i].active)
                    {
                        projectileObjects[j].transform.position = new Vector2((float)projectiles[i].position.x, (float)projectiles[i].position.y);
                        projectileObjects[j].GetComponent<SpriteRenderer>().flipX = projectiles[i].flip;
                        projectileObjects[j].GetComponent<DemonicsAnimator>().SetAnimation("Idle", projectiles[i].animationFrames);
                        ShowAttack(projectileObjects[j].transform.GetChild(0).GetComponent<CollisionVisualizer>(), projectiles[i].hitbox);
                    }
                }
            }
        }
    }
    /// <summary>Attack hitbox of a projectile / assist: yellow in the hurtbox view (key 5), else the training view.</summary>
    private static void ShowAttack(CollisionVisualizer visualizer, ColliderNetwork hitbox)
    {
        if (visualizer == null)
            return;
        if (TrainingSettings.ShowHurtboxes)
            visualizer.ShowAttackBox(hitbox);
        else
        {
            visualizer.HideHurtbox();
            visualizer.ShowBox(hitbox);
        }
    }

    private void UpdateAssists(int index, ShadowNetwork shadow)
    {
        GameObject assistObject = ObjectPoolingManager.Instance.GetAssistPool(index, shadow.projectile.name);
        if (assistObject != null)
        {
            assistObject.SetActive(shadow.projectile.active);
            if (shadow.projectile.active)
            {
                assistObject.transform.position = new Vector2((float)shadow.projectile.position.x, (float)shadow.projectile.position.y);
                assistObject.transform.right = new Vector2((float)shadow.spawnRotation.x, (float)shadow.spawnRotation.y * shadow.flip);
                assistObject.GetComponent<SpriteRenderer>().flipX = shadow.projectile.flip;
                assistObject.GetComponent<DemonicsAnimator>().SetAnimation("Idle", shadow.projectile.animationFrames);
                ShowAttack(assistObject.transform.GetChild(0).GetComponent<CollisionVisualizer>(), shadow.projectile.hitbox);
            }
        }
    }
    private void Update()
    {
        if (gameManager.IsRunning)
            UpdateGameView(gameManager.Runner);
    }
}
