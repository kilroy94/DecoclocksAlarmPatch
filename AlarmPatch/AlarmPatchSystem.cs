using System;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace DecoClockAlarmPatch;

public sealed class AlarmPatchSystem : ModSystem
{
    internal const string HarmonyId = "decoclockalarmspatch.dialogs";

    internal AlarmPatchConfig Config { get; private set; } = new();

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockEntityBehaviorClass("DecoClockAlarm", typeof(AlarmBehavior));
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        try
        {
            Config = api.LoadModConfig<AlarmPatchConfig>("DecoclocksAlarmPatchConfig.json") ?? new AlarmPatchConfig();
            Config.AlarmSoundRadius = Math.Clamp(Config.AlarmSoundRadius, 1, 256);
            api.StoreModConfig(Config, "DecoclocksAlarmPatchConfig.json");
        }
        catch (Exception exception)
        {
            Mod.Logger.Error("Could not load DecoclocksAlarmPatchConfig.json; using default alarm settings.");
            Mod.Logger.Error(exception);
            Config = new AlarmPatchConfig();
        }
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        new Harmony(HarmonyId).PatchAll(typeof(AlarmPatchSystem).Assembly);
    }

    public override void Dispose()
    {
        new Harmony(HarmonyId).UnpatchAll(HarmonyId);
    }
}
