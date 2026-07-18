using System;
using System.Reflection;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace DecoClockAlarmPatch;

public sealed class AlarmBehavior(BlockEntity blockentity) : BlockEntityBehavior(blockentity)
{
    public const int AlarmSettingsPacketId = 5970470;

    private const string EnabledKey = "decoclockalarmspatchAlarmEnabled";
    private const string HourKey = "decoclockalarmspatchAlarmHour";
    private const string MinuteKey = "decoclockalarmspatchAlarmMinute";
    private const string SoundRadiusKey = "decoclockalarmspatchAlarmSoundRadius";
    private const string ChimeCountKey = "decoclockalarmspatchAlarmChimeCount";
    private const string LastFiredDayKey = "decoclockalarmspatchAlarmLastFiredDay";
    private const float AlarmVolume = 10f;

    private PropertyInfo? muteSoundsProperty;
    private long lastAlarmCheckTotalMinute;
    private bool soundRadiusWasLoaded;
    private int remainingChimes;

    public bool AlarmEnabled { get; private set; }
    public int AlarmHour { get; private set; }
    public int AlarmMinute { get; private set; }
    public int AlarmSoundRadius { get; private set; } = 24;
    public int AlarmChimeCount { get; private set; } = 1;
    public int AlarmLastFiredDay { get; private set; } = int.MinValue;

    public override void Initialize(ICoreAPI api, JsonObject properties)
    {
        base.Initialize(api, properties);
        muteSoundsProperty = Blockentity.GetType().GetProperty("MuteSounds", BindingFlags.Instance | BindingFlags.Public);

        if (api.Side == EnumAppSide.Server)
        {
            if (!soundRadiusWasLoaded)
            {
                AlarmSoundRadius = api.ModLoader.GetModSystem<AlarmPatchSystem>().Config.AlarmSoundRadius;
                Blockentity.MarkDirty(true);
            }
            lastAlarmCheckTotalMinute = GetCurrentTotalMinute();
            Blockentity.RegisterGameTickListener(CheckAlarm, 1500);
        }
    }

    public override void OnReceivedClientPacket(IPlayer fromPlayer, int packetid, byte[] data)
    {
        if (packetid != AlarmSettingsPacketId || data == null || data.Length != 17)
        {
            return;
        }

        bool enabled = BitConverter.ToBoolean(data, 0);
        int hour = BitConverter.ToInt32(data, 1);
        int minute = BitConverter.ToInt32(data, 5);
        int soundRadius = BitConverter.ToInt32(data, 9);
        int chimeCount = BitConverter.ToInt32(data, 13);
        if (hour < 0 || hour > 23 || minute < 0 || minute > 59 ||
            soundRadius < 1 || soundRadius > 256 || chimeCount < 1 || chimeCount > 12)
        {
            return;
        }

        bool rearmAlarm = AlarmEnabled != enabled || AlarmHour != hour ||
            AlarmMinute != minute || AlarmChimeCount != chimeCount;
        AlarmEnabled = enabled;
        AlarmHour = hour;
        AlarmMinute = minute;
        AlarmSoundRadius = soundRadius;
        AlarmChimeCount = chimeCount;
        remainingChimes = 0;
        if (rearmAlarm)
        {
            AlarmLastFiredDay = int.MinValue;
        }
        lastAlarmCheckTotalMinute = GetCurrentTotalMinute();
        Blockentity.MarkDirty(true);
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
    {
        AlarmEnabled = tree.GetBool(EnabledKey, false);
        AlarmHour = tree.GetInt(HourKey, 0);
        AlarmMinute = tree.GetInt(MinuteKey, 0);
        int loadedSoundRadius = tree.GetInt(SoundRadiusKey, -1);
        soundRadiusWasLoaded = loadedSoundRadius >= 1 && loadedSoundRadius <= 256;
        if (soundRadiusWasLoaded)
        {
            AlarmSoundRadius = loadedSoundRadius;
        }
        AlarmChimeCount = tree.GetInt(ChimeCountKey, 1);
        if (AlarmChimeCount < 1 || AlarmChimeCount > 12)
        {
            AlarmChimeCount = 1;
        }
        AlarmLastFiredDay = tree.GetInt(LastFiredDayKey, int.MinValue);

        if (AlarmHour < 0 || AlarmHour > 23 || AlarmMinute < 0 || AlarmMinute > 59)
        {
            AlarmEnabled = false;
            AlarmHour = 0;
            AlarmMinute = 0;
        }
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        tree.SetBool(EnabledKey, AlarmEnabled);
        tree.SetInt(HourKey, AlarmHour);
        tree.SetInt(MinuteKey, AlarmMinute);
        tree.SetInt(SoundRadiusKey, AlarmSoundRadius);
        tree.SetInt(ChimeCountKey, AlarmChimeCount);
        tree.SetInt(LastFiredDayKey, AlarmLastFiredDay);
    }

    private long GetCurrentTotalMinute()
    {
        return (long)Math.Floor(Api.World.Calendar.TotalDays * 24d * 60d);
    }

    private bool IsMuted()
    {
        return muteSoundsProperty?.GetValue(Blockentity) is true;
    }

    private void CheckAlarm(float dt)
    {
        if (remainingChimes > 0)
        {
            if (!AlarmEnabled || IsMuted())
            {
                remainingChimes = 0;
            }
            else
            {
                PlayAlarmChime();
                remainingChimes--;
            }
        }

        long currentTotalMinute = GetCurrentTotalMinute();
        if (currentTotalMinute <= lastAlarmCheckTotalMinute)
        {
            lastAlarmCheckTotalMinute = currentTotalMinute;
            return;
        }

        if (AlarmEnabled)
        {
            const int minutesPerDay = 24 * 60;
            int alarmMinuteOfDay = AlarmHour * 60 + AlarmMinute;
            long alarmDay = (currentTotalMinute - alarmMinuteOfDay) / minutesPerDay;
            long alarmTotalMinute = alarmDay * minutesPerDay + alarmMinuteOfDay;

            if (lastAlarmCheckTotalMinute < alarmTotalMinute &&
                alarmTotalMinute <= currentTotalMinute &&
                alarmDay > AlarmLastFiredDay)
            {
                AlarmLastFiredDay = alarmDay > int.MaxValue ? int.MaxValue : (int)alarmDay;
                if (!IsMuted())
                {
                    PlayAlarmChime();
                    remainingChimes = AlarmChimeCount - 1;
                }
                Blockentity.MarkDirty(true);
            }
        }

        lastAlarmCheckTotalMinute = currentTotalMinute;
    }

    private void PlayAlarmChime()
    {
        Api.World.PlaySoundAt(
            new AssetLocation("decoclockrevival:sounds/chimeend1"),
            Pos,
            0.5,
            null,
            false,
            AlarmSoundRadius,
            AlarmVolume
        );
    }
}
