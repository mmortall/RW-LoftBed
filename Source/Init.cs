using System;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace zed_0xff.LoftBed
{
    [StaticConstructorOnStartup]
    public class Init
    {
        private const string CoreSkPackageId = "skyarkhangel.HSK";
        private const string LegacyLoftBedHarmonyId = "zed_0xff.LoftBed";
        private const string HskFixHarmonyId = "mmortall.LoftBed.HSK";

        // Matches LoadFolders.xml: HSK bundles Core_SK LoftBeds only on 1.6+.
        // On 1.4 and 1.5, HSK did not bundle LoftBeds, so standalone mode must run.
        public static bool IsHskActive
        {
            get
            {
#if RW16
                return ModLister.GetActiveModWithIdentifier(CoreSkPackageId, ignorePostfix: true) != null;
#else
                return false;
#endif
            }
        }

        static Init()
        {
            string version = typeof(Init).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? typeof(Init).Assembly.GetName().Version?.ToString()
                ?? "unknown";

            if (!IsHskActive)
            {
                VThingDefOf.LoftBed = DefDatabase<ThingDef>.GetNamedSilentFail("LoftBed");
                Harmony harmony = new Harmony(LegacyLoftBedHarmonyId);
                harmony.PatchAll(typeof(Init).Assembly);
                Log.Message($"[LoftBed] Initialized standalone mode (v{version}).");
                return;
            }

            MethodInfo getCurOccupant = AccessTools.Method(
                typeof(Building_Bed),
                nameof(Building_Bed.GetCurOccupant),
                new[] { typeof(int) });
            MethodInfo currentBed = AccessTools.Method(
                typeof(RestUtility),
                nameof(RestUtility.CurrentBed),
                new[] { typeof(Pawn), typeof(int?).MakeByRefType() });
            MethodInfo isValidBedFor = AccessTools.Method(
                typeof(RestUtility),
                nameof(RestUtility.IsValidBedFor));
            MethodInfo tuckIntoBed = AccessTools.Method(
                typeof(RestUtility),
                nameof(RestUtility.TuckIntoBed),
                new[] { typeof(Building_Bed), typeof(Pawn), typeof(Pawn), typeof(bool) });

            MethodInfo occupantPostfix = AccessTools.Method(typeof(Patch_GetCurOccupant), "Postfix");
            MethodInfo currentBedPostfix = AccessTools.Method(typeof(Patch_CurrentBed), "Postfix");
            MethodInfo isValidBedForPostfix = AccessTools.Method(typeof(Patch_IsValidBedFor), "Postfix");
            MethodInfo tuckIntoBedPrefix = AccessTools.Method(typeof(Patch_TuckIntoBed), "Prefix");

            if (getCurOccupant == null || currentBed == null || isValidBedFor == null || tuckIntoBed == null
                || occupantPostfix == null || currentBedPostfix == null || isValidBedForPostfix == null || tuckIntoBedPrefix == null)
            {
                Log.Error($"[LoftBed] HSK compatibility init failed to resolve required patch methods (v{version}); leaving Core_SK patches untouched.");
                return;
            }

            Harmony hskHarmony = new Harmony(HskFixHarmonyId);
            UnpatchCoreSkLoftBedPostfixes(hskHarmony, getCurOccupant, currentBed);

            hskHarmony.Patch(getCurOccupant, postfix: new HarmonyMethod(occupantPostfix));
            hskHarmony.Patch(currentBed, postfix: new HarmonyMethod(currentBedPostfix));
            hskHarmony.Patch(isValidBedFor, postfix: new HarmonyMethod(isValidBedForPostfix));
            hskHarmony.Patch(tuckIntoBed, prefix: new HarmonyMethod(tuckIntoBedPrefix));

            // Safety net in case mod load order placed this mod above Core_SK.
            LongEventHandler.QueueLongEvent(
                () => UnpatchCoreSkLoftBedPostfixes(hskHarmony, getCurOccupant, currentBed),
                null,
                doAsynchronously: false,
                null);

            Log.Message($"[LoftBed] Initialized HSK compatibility fix mode (v{version}).");
        }

        private static void UnpatchCoreSkLoftBedPostfixes(Harmony harmony, MethodInfo getCurOccupant, MethodInfo currentBed)
        {
            harmony.Unpatch(getCurOccupant, HarmonyPatchType.Postfix, LegacyLoftBedHarmonyId);
            harmony.Unpatch(currentBed, HarmonyPatchType.Postfix, LegacyLoftBedHarmonyId);
        }
    }
}
