using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using Minigame;
using Minigame.Fishing;
using UnityEngine;

namespace AutoFisher;

[BepInPlugin(MyPluginInfo.PLUGIN_GUID, MyPluginInfo.PLUGIN_NAME, MyPluginInfo.PLUGIN_VERSION)]
public class Plugin : BaseUnityPlugin
{
    private ConfigEntry<bool> _isEnabled;
    private Coroutine _biteMonitor;
    // TODO: Configurable sliding reaction time?
    private const float ReactionTime = 0.1f;

    private void Awake()
    {
        _isEnabled = Config.Bind("AutoFisher", "Enabled", true, "Enable/disable fishing automation");

        // These events are static, so they outlive each FishingController. Subscribe one time only.
        // A duplicate handler calls Reel() twice for each crit, and the game counts the second call as a fail.
        FishingController.GameStateChange += HandleStateChange;
        FishingController.IndicateFishingCrit += HandleFishingCrit;
    }

    private void HandleStateChange(MinigameState state)
    {
        Logger.LogDebug($"Fishing state changed to: {state}");

        switch (state)
        {
            case MinigameState.Setup:
                Logger.LogDebug("Fishing minigame setup detected");
                break;
                
            case MinigameState.Pregame:
                if (!_isEnabled.Value) break;
                Logger.LogDebug("Fishing pregame state - waiting for a bite");
                if (_biteMonitor != null) StopCoroutine(_biteMonitor);
                _biteMonitor = StartCoroutine(MonitorForBite());
                break;
                
            case MinigameState.Active:
                Logger.LogDebug("Fishing minigame active - automation ready");
                break;
                
            case MinigameState.Win:
                Logger.LogInfo("Fishing minigame won!");
                break;
                
            case MinigameState.Lose:
                Logger.LogWarning("Fishing minigame lost - this should not happen with automation");
                break;
                
            case MinigameState.Canceled:
                Logger.LogDebug("Fishing minigame was canceled");
                break;
                
            case MinigameState.InActive:
                Logger.LogDebug("Fishing minigame ended");
                break;
        }
    }
    
    private IEnumerator MonitorForBite()
    {
        while (FishingController.Instance && FishingController.GameState == MinigameState.Pregame)
        {
            var activeRod = FishingRod.ActiveRod;
            if (activeRod?.line?.state == FishingLineBehaviour.LineState.Biting)
            {
                Logger.LogInfo("Bite detected, starting minigame!");
                FishingController.Instance.hooked = true;
                yield break;
            }
        
            yield return new WaitForSeconds(0.05f);
        }
    }

    private void HandleFishingCrit(FishingPattern.FishingCritType critType)
    {
        if (!_isEnabled.Value || FishingController.GameState != MinigameState.Active)
            return;

        if (critType == FishingPattern.FishingCritType.Good)
        {
            Logger.LogDebug("Simulating fishing input");
            StartCoroutine(DelayedResponse());
        }
        else if (critType == FishingPattern.FishingCritType.Bad)
        {
            Logger.LogDebug($"Skipping bad click window");
        }
    }

    private IEnumerator DelayedResponse()
    {
        yield return new WaitForSeconds(ReactionTime);
        if (CanReel())
        {
            SimulatePlayerInput();
        }
        else
        {
            Logger.LogDebug("Skipping reel, the crit window is closed or already used");
        }
    }

    // The game counts a reel as a fail outside a good window, or after an attempt in the same window.
    private static bool CanReel()
    {
        var controller = FishingController.Instance;
        return controller
               && FishingController.GameState == MinigameState.Active
               && FishingController.CurrentRelativeTime == 0
               && FishingController.CurrentCrit?.Type == FishingPattern.FishingCritType.Good
               && !controller.attemptMade;
    }

    private void SimulatePlayerInput()
    {
        try
        {
            var player = Player.Instance;
            if (player?.currentState is Lenstate_Fishing fishingState)
            {
                fishingState.Reel();
            }
            else
            {
                Logger.LogWarning("Player is not in fishing state when trying to reel");
            }
        }
        catch (System.Exception ex)
        {
            Logger.LogError($"Failed to simulate player input: {ex.Message}");
        }
    }

    private void OnDestroy()
    {
        FishingController.GameStateChange -= HandleStateChange;
        FishingController.IndicateFishingCrit -= HandleFishingCrit;
    }
}