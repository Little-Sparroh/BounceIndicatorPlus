using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Object = UnityEngine.Object;

[HarmonyPatch]
public static class GunBouncePatches
{
    private static readonly FieldInfo FireDataField = AccessTools.Field(typeof(Gun), "fireData");
    private static readonly FieldInfo ShotsFiredField = AccessTools.Field(typeof(Gun), "shotsFiredSinceStartedFiring");
    private static readonly Vector3[] PositionsBuffer = new Vector3[2];

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Gun), "Update")]
    public static void Update_Postfix(Gun __instance)
    {
        try
        {
            if (!__instance.IsOwner || !__instance.Active)
                return;

            HandleBounceIndicators(__instance);
        }
        catch (Exception ex)
        {
            BounceIndicatorPlusPlugin.Logger.LogError($"Update postfix failed: {ex.Message}");
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Gun), "Disable")]
    public static void Disable_Postfix(Gun __instance)
    {
        AllBounceIndicators.HideGun(__instance);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(Gun), "OnDestroy")]
    public static void OnDestroy_Postfix(Gun __instance)
    {
        AllBounceIndicators.CleanupGun(__instance);
    }

    private static void HandleBounceIndicators(Gun gun)
    {
        if (!ConfigManager.EnableAllBounceIndicators.Value)
            return;


        AllBounceIndicators.TryCaptureMaterialFromGun(gun);

        ref var gunData = ref gun.GunData;
        var maxBounces = gunData.maxBounces;
        if (maxBounces < 1)
            return;

        if (!AllBounceIndicators.BounceLines.TryGetValue(gun, out var bounceLines))
        {
            bounceLines = new List<LineRenderer>();
            AllBounceIndicators.BounceLines[gun] = bounceLines;
        }

        if (AllBounceIndicators.BounceLinePrefab == null)
            AllBounceIndicators.BounceLinePrefab = AllBounceIndicators.CreateBounceLinePrefab();


        var bulletsPerShot = Mathf.Max(1, gunData.bulletsPerShot);
        var totalSegmentsNeeded = bulletsPerShot * maxBounces;

        while (bounceLines.Count < totalSegmentsNeeded)
        {
            var line = Object.Instantiate(AllBounceIndicators.BounceLinePrefab);

            line.sharedMaterial = AllBounceIndicators.CreateUniqueLineMaterial();
            AllBounceIndicators.ApplyColorToLine(line, ConfigManager.GetSelectedColor());
            bounceLines.Add(line);
        }


        var player = gun.Player;
        if (player != null && (player.IsSprinting || player.IsFireLocked))
        {
            AllBounceIndicators.HideGun(gun);
            return;
        }

        UpdateBounceLines(gun, bounceLines, maxBounces, bulletsPerShot);
    }

    private static void UpdateBounceLines(Gun gun, List<LineRenderer> bounceLines, int maxBounces, int bulletsPerShot)
    {
        try
        {
            gun.PrepareFireData();

            if (FireDataField == null)
                return;

            var fireData = (FireData)FireDataField.GetValue(gun);
            ref var gunData = ref gun.GunData;

            var isFirstShot = ShotsFiredField == null || (int)ShotsFiredField.GetValue(gun) == 0;
            var range = gunData.rangeData.maxDamageRange;
            if (range <= 0f)
                range = 50f;

            var bounceDrawLength = gunData.rangeData.falloffStartDistance;
            if (bounceDrawLength <= 0f)
                bounceDrawLength = 15f;

            var collisionMask = gunData.surfaceCollisionMask | gunData.targetCollisionMask;
            var lineIndex = 0;


            var savedSpreadRandom = SpreadDirectionHelper.CaptureSpreadRandom(gun);
            try
            {
                for (var bulletIndex = 0; bulletIndex < bulletsPerShot && lineIndex < bounceLines.Count; bulletIndex++)
                {
                    var currentPosition = fireData.firePosition;
                    var currentDirection = SpreadDirectionHelper.GetDirection(gun, fireData, bulletIndex, isFirstShot);

                    if (!IBullet.RaycastForBullet(currentPosition, currentDirection, range, collisionMask, 0f,
                            out var firstHit))
                        continue;

                    currentPosition = firstHit.point;
                    currentDirection = Vector3.Reflect(currentDirection, firstHit.normal);

                    for (var bounceIndex = 0; bounceIndex < maxBounces && lineIndex < bounceLines.Count; bounceIndex++)
                    {
                        var segmentStart = currentPosition;

                        if (IBullet.RaycastForBullet(currentPosition, currentDirection, range, collisionMask, 0f,
                                out var bounceHit))
                        {
                            PositionsBuffer[0] = segmentStart;
                            PositionsBuffer[1] = bounceHit.point;
                            bounceLines[lineIndex].SetPositions(PositionsBuffer);
                            bounceLines[lineIndex].gameObject.SetActive(true);

                            currentPosition = bounceHit.point;
                            currentDirection = Vector3.Reflect(currentDirection, bounceHit.normal);
                            lineIndex++;
                        }
                        else
                        {
                            PositionsBuffer[0] = segmentStart;
                            PositionsBuffer[1] = currentPosition + currentDirection * bounceDrawLength;
                            bounceLines[lineIndex].SetPositions(PositionsBuffer);
                            bounceLines[lineIndex].gameObject.SetActive(true);
                            lineIndex++;
                            break;
                        }
                    }
                }
            }
            finally
            {
                SpreadDirectionHelper.RestoreSpreadRandom(gun, savedSpreadRandom);
            }

            while (lineIndex < bounceLines.Count)
            {
                if (bounceLines[lineIndex].gameObject.activeSelf)
                    bounceLines[lineIndex].gameObject.SetActive(false);
                lineIndex++;
            }
        }
        catch (Exception ex)
        {
            BounceIndicatorPlusPlugin.Logger.LogError($"UpdateBounceLines failed: {ex.Message}");
        }
    }
}