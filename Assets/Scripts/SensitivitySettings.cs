using System;
using UnityEngine;

// Look (mouse) sensitivity chosen by the player.
//  - It is a MULTIPLIER on FPSPlayer.mouseSensitivity: 1 = the value you set in the Inspector, 0.5 = half, 2 = double.
//  - Saved with PlayerPrefs, so the choice made in the main menu is used in the game (and next time you play).
// Use it from code:  SensitivitySettings.Set(1.5f);   float m = SensitivitySettings.Multiplier;
public static class SensitivitySettings
{
    const string Key = "LookSensitivity";

    public const float Min = 0.2f;
    public const float Max = 3f;
    public const float Default = 1f;

    public static event Action<float> Changed;

    static float cached = -1f;

    public static float Multiplier
    {
        get
        {
            if (cached < 0f) cached = Mathf.Clamp(PlayerPrefs.GetFloat(Key, Default), Min, Max);
            return cached;
        }
    }

    public static void Set(float value)
    {
        value = Mathf.Clamp(value, Min, Max);
        cached = value;
        PlayerPrefs.SetFloat(Key, value);       // written to disk by Save() / when the game quits
        if (Changed != null) Changed(value);
    }

    public static void Save() { PlayerPrefs.Save(); }
}
