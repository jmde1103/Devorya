using UnityEngine;

public partial class BattleManager
{
    private BattleTileCursor tileCursor;

    private void OnEnable()
    {
        if (tileCursor != null) return;
        var asset = Resources.Load<GameObject>("DevoryaTileCursor");
        var prefab = asset != null ? asset.GetComponent<BattleTileCursor>() : null;
        if (prefab == null)
        {
            Debug.LogWarning("[TileCursor] Missing DevoryaTileCursor prefab.", this);
            return;
        }
        tileCursor = Instantiate(prefab, transform, false);
        tileCursor.name = "Tile Hover Cursor";
        tileCursor.Bind(this);
    }

    internal Tile CursorTarget()
    {
        if (!isActiveAndEnabled || boardManager == null || pixelCameraController == null ||
            !pixelCameraController.isActiveAndEnabled || isBattleEnded || isBattleIntroActive ||
            isBattleAnnouncementPlaying || isActionAnimating || isResolvingTurnEnd ||
            (!isPlayerDeploymentPhase && currentTurn != BattleTurn.Player) ||
            (eventSequenceController != null && eventSequenceController.IsDialogueBlockingBattleInput))
            return null;

        Tile tile = ReadHoverTile();
        return tile != null && tile.isActiveAndEnabled &&
            boardManager.GetTile(tile.X, tile.Y) == tile ? tile : null;
    }
}
