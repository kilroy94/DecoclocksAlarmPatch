using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace DecoClockAlarmPatch;

[HarmonyPatch]
internal static class AlarmDialogPatches
{
    private const string ElementPrefix = "decoclockalarmspatch-";

    private static IEnumerable<MethodBase> TargetMethods()
    {
        string[] dialogTypeNames =
        [
            "DecoClockRevival.UI.Dialog.GuiDialogBigClock",
            "DecoClockRevival.UI.Dialog.GuiDialogWallClock",
            "DecoClockRevival.UI.Dialog.GuiDialogCuckooClock",
            "DecoClockRevival.UI.Dialog.GuiDialogGrandfatherClock"
        ];

        foreach (string typeName in dialogTypeNames)
        {
            Type? dialogType = AccessTools.TypeByName(typeName);
            MethodInfo? composeMethod = dialogType == null ? null : AccessTools.Method(dialogType, "ComposeDialog");
            if (composeMethod != null)
            {
                yield return composeMethod;
            }
        }
    }

    private static void Postfix(object __instance)
    {
        if (__instance is not GuiDialog dialog || dialog.SingleComposer == null)
        {
            return;
        }

        BlockPos? pos = GetDialogPosition(__instance);
        if (pos == null)
        {
            return;
        }

        GuiComposer composer = dialog.SingleComposer;
        bool addedControls = composer.GetElement(ElementPrefix + "enabled") == null;
        if (addedControls)
        {
            ElementBounds? backgroundBounds = GetMainBackgroundBounds(composer);
            if (backgroundBounds == null)
            {
                return;
            }
            AddAlarmControls(composer, pos, backgroundBounds);
        }

        PopulateAlarmControls(composer, composer.Api, pos);
        if (addedControls)
        {
            composer.ReCompose();
        }
    }

    private static BlockPos? GetDialogPosition(object instance)
    {
        for (Type? type = instance.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo? property = type.GetProperty(
                "Pos",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
            );
            if (property?.GetValue(instance) is BlockPos pos)
            {
                return pos;
            }
        }
        return null;
    }

    private static ElementBounds? GetMainBackgroundBounds(GuiComposer composer)
    {
        FieldInfo? elementsField = AccessTools.Field(typeof(GuiComposer), "staticElements");
        if (elementsField?.GetValue(composer) is IDictionary elements)
        {
            foreach (DictionaryEntry entry in elements)
            {
                if (entry.Value is GuiElementDialogBackground background)
                {
                    return background.Bounds;
                }
            }
        }
        return null;
    }

    private static void AddAlarmControls(GuiComposer composer, BlockPos pos, ElementBounds backgroundBounds)
    {
        const double top = 315;
        bool adjustingHour = false;
        bool adjustingMinute = false;
        bool adjustingRadius = false;
        bool adjustingChimeCount = false;

        void ClampHour(string text)
        {
            ClampInput(composer, ElementPrefix + "hour", text, 23, ref adjustingHour);
        }

        void ClampMinute(string text)
        {
            ClampInput(composer, ElementPrefix + "minute", text, 59, ref adjustingMinute);
        }

        void ClampRadius(string text)
        {
            ClampInput(composer, ElementPrefix + "radius", text, 1, 256, ref adjustingRadius);
        }

        void ClampChimeCount(string text)
        {
            ClampInput(composer, ElementPrefix + "chimecount", text, 1, 12, ref adjustingChimeCount);
        }

        composer.Composed = false;
        composer
            .BeginChildElements(backgroundBounds)
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top, 220, 20))
            .AddStaticText(Lang.Get("decoclockalarmspatch:enable-alarm"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top + 25, 150, 25))
            .AddSwitch(null, ElementBounds.Fixed(180, top + 18, 40, 30), ElementPrefix + "enabled")
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm-24-hour-time"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top + 55, 220, 20))
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm-hour"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top + 82, 100, 20))
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm-minute"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(120, top + 82, 100, 20))
            .AddNumberInput(ElementBounds.Fixed(0, top + 104, 80, 30), ClampHour, CairoFont.WhiteSmallText(), ElementPrefix + "hour")
            .AddNumberInput(ElementBounds.Fixed(120, top + 104, 80, 30), ClampMinute, CairoFont.WhiteSmallText(), ElementPrefix + "minute")
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm-sound-radius"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top + 142, 160, 20))
            .AddNumberInput(ElementBounds.Fixed(170, top + 136, 50, 30), ClampRadius, CairoFont.WhiteSmallText(), ElementPrefix + "radius")
            .AddStaticText(Lang.Get("decoclockalarmspatch:alarm-chime-count"), CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, top + 178, 160, 20))
            .AddNumberInput(ElementBounds.Fixed(170, top + 172, 50, 30), ClampChimeCount, CairoFont.WhiteSmallText(), ElementPrefix + "chimecount")
            .AddButton(
                Lang.Get("decoclockalarmspatch:save-alarm"),
                () => SaveAlarm(composer, composer.Api, pos),
                ElementBounds.Fixed(0, top + 214, 100, 30),
                EnumButtonStyle.Normal,
                ElementPrefix + "save"
            )
            .AddStaticText("", CairoFont.WhiteSmallText(), ElementBounds.Fixed(110, top + 216, 110, 40), ElementPrefix + "status")
            .EndChildElements();

        composer.GetNumberInput(ElementPrefix + "hour").IntMode = true;
        composer.GetNumberInput(ElementPrefix + "minute").IntMode = true;
        composer.GetNumberInput(ElementPrefix + "radius").IntMode = true;
        composer.GetNumberInput(ElementPrefix + "chimecount").IntMode = true;
    }

    private static void ClampInput(GuiComposer composer, string key, string text, int maximum, ref bool adjusting)
    {
        ClampInput(composer, key, text, 0, maximum, ref adjusting);
    }

    private static void ClampInput(GuiComposer composer, string key, string text, int minimum, int maximum, ref bool adjusting)
    {
        if (adjusting || text.Length == 0 || text == "-")
        {
            return;
        }

        int value = int.TryParse(text, out int parsed) ? Math.Clamp(parsed, minimum, maximum) : minimum;
        string clampedText = value.ToString();
        if (clampedText == text)
        {
            return;
        }

        adjusting = true;
        composer.GetNumberInput(key).SetValue(clampedText);
        adjusting = false;
    }

    private static void PopulateAlarmControls(GuiComposer composer, ICoreClientAPI capi, BlockPos pos)
    {
        AlarmBehavior? alarm = capi.World.BlockAccessor.GetBlockEntity(pos)?.GetBehavior<AlarmBehavior>();
        composer.GetSwitch(ElementPrefix + "enabled").SetValue(alarm?.AlarmEnabled ?? false);
        composer.GetNumberInput(ElementPrefix + "hour").SetValue(alarm?.AlarmHour ?? 0);
        composer.GetNumberInput(ElementPrefix + "minute").SetValue(alarm?.AlarmMinute ?? 0);
        composer.GetNumberInput(ElementPrefix + "radius").SetValue(alarm?.AlarmSoundRadius ?? 24);
        composer.GetNumberInput(ElementPrefix + "chimecount").SetValue(alarm?.AlarmChimeCount ?? 1);
    }

    private static bool SaveAlarm(GuiComposer composer, ICoreClientAPI capi, BlockPos pos)
    {
        int.TryParse(composer.GetNumberInput(ElementPrefix + "hour").GetText(), out int hour);
        int.TryParse(composer.GetNumberInput(ElementPrefix + "minute").GetText(), out int minute);
        bool parsedRadius = int.TryParse(composer.GetNumberInput(ElementPrefix + "radius").GetText(), out int soundRadius);
        bool parsedChimeCount = int.TryParse(composer.GetNumberInput(ElementPrefix + "chimecount").GetText(), out int chimeCount);
        hour = Math.Clamp(hour, 0, 23);
        minute = Math.Clamp(minute, 0, 59);
        soundRadius = parsedRadius ? Math.Clamp(soundRadius, 1, 256) : 24;
        chimeCount = parsedChimeCount ? Math.Clamp(chimeCount, 1, 12) : 1;
        composer.GetNumberInput(ElementPrefix + "hour").SetValue(hour);
        composer.GetNumberInput(ElementPrefix + "minute").SetValue(minute);
        composer.GetNumberInput(ElementPrefix + "radius").SetValue(soundRadius);
        composer.GetNumberInput(ElementPrefix + "chimecount").SetValue(chimeCount);

        byte[] data = new byte[17];
        data[0] = composer.GetSwitch(ElementPrefix + "enabled").On ? (byte)1 : (byte)0;
        BitConverter.GetBytes(hour).CopyTo(data, 1);
        BitConverter.GetBytes(minute).CopyTo(data, 5);
        BitConverter.GetBytes(soundRadius).CopyTo(data, 9);
        BitConverter.GetBytes(chimeCount).CopyTo(data, 13);
        capi.Network.SendBlockEntityPacket(pos, AlarmBehavior.AlarmSettingsPacketId, data);

        string statusKey = data[0] == 0 ? "alarm-disabled" : "alarm-saved";
        SetStatus(composer, Lang.Get("decoclockalarmspatch:" + statusKey));
        return true;
    }

    private static void SetStatus(GuiComposer composer, string text)
    {
        composer.GetStaticText(ElementPrefix + "status").SetValue(text);
        composer.ReCompose();
    }
}
