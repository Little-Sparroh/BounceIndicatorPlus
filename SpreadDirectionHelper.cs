using UnityEngine;
using Random = Pigeon.Math.Random;

internal static class SpreadDirectionHelper
{
    public static Random CaptureSpreadRandom(Gun gun)
    {
        return gun.GunData.spreadData.spreadRandom;
    }

    public static void RestoreSpreadRandom(Gun gun, Random saved)
    {
        gun.GunData.spreadData.spreadRandom = saved;
    }


    public static Vector3 GetDirection(Gun gun, in FireData fireData, int shotIndex, bool isFirstShot)
    {
        ref var gunData = ref gun.GunData;

        var euler = fireData.bulletRotation.eulerAngles;
        var spread = gun.GetSpread(shotIndex);
        if (isFirstShot)
            spread *= gunData.firstShotSpreadMultiplier;

        euler.y += spread.x;
        euler.x += spread.y;
        return Quaternion.Euler(euler) * Vector3.forward;
    }
}