using Il2Cpp;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppNaninovel;
using Il2CppNaninovel.Commands;

namespace PlayableRivals;

public sealed partial class RivalMod
{
    private const string HeldPieceResource = "rivals_held_piece";
    private bool HasLivingHeldPiece => Enumerable.Range(1, Math.Max(0, Number("enemyMaxCount")))
        .Any(slot => IsOwnedHeldSplit("enemy" + slot) && Number("enemy" + slot + "Health") > 0);
    private static readonly string[] HeldPieceFields =
        { "SpawnSerial", "BattleSerial", "Cost", "MaxHp", "LifestealTotal", "RecoveryScheduled", "Consumed" };

    private int HeldPieceNumber(string target, string field) => Number(target + "RivalsHeld" + field);
    private void WriteHeldPiece(string target, string field, int value)
    {
        Write(target + "RivalsHeld" + field, value);
        // Retain a latest-piece mirror for legacy save diagnostics, never for ownership or rewards.
        if (target == "enemy" + Number(HeldKey + "PieceSlot")) Write(HeldKey + "Piece" + field, value);
    }

    private void MigrateHeldPieces()
    {
        if (Number(HeldKey + "Schema") >= 2) return;
        string target = "enemy" + Number(HeldKey + "PieceSlot");
        if (Number(HeldKey + "PieceSlot") > 0 && Read(target + "ResourceName") == HeldPieceResource &&
            Read(HeldKey + "PieceOwner") == "partner" && Number(HeldKey + "PieceBattleSerial") == Number(HeldKey + "BattleSerial") &&
            Number(target + "RivalsHeldSpawnSerial") == Number(HeldKey + "PieceSpawnSerial") &&
            Number(target + "RivalsHeldBattleSerial") == Number(HeldKey + "BattleSerial"))
        {
            foreach (string field in HeldPieceFields) Write(target + "RivalsHeld" + field, Number(HeldKey + "Piece" + field));
            Write(target + "RivalsHeldOwner", "partner");
        }
        Write(HeldKey + "Schema", 2);
    }

    private void InstallHeldSplitHooks()
    {
        Patch(typeof(EnemyService), nameof(EnemyService.FindEnemyDataByResourceName), nameof(ResolveHeldPiece), types: new[] { typeof(string) });
        Patch(typeof(EnemyDataFunctions), nameof(EnemyDataFunctions.FindEnemyDataByResourceName), nameof(ResolveHeldPiece), types: new[] { typeof(string), typeof(EnemyDataBase) });
        Patch(typeof(BattleEnemySpriteController), "ResolveEnemySpriteResourceName", nameof(ResolveHeldPieceSprite));
    }

    private static bool ResolveHeldPiece(string __0, ref EnemyData __result)
    {
        if (__0 != HeldPieceResource || active is not { } mod) return true;
        __result = mod.CreateHeldPieceData(Math.Max(1, mod.Number(HeldKey + "PieceMaxHp")));
        return false;
    }

    private static void ResolveHeldPieceSprite(ref string __0)
    {
        if (__0 == HeldPieceResource) __0 = "slimePiece";
    }

    private EnemyData CreateHeldPieceData(int hp)
    {
        var source = Engine.GetService<EnemyService>().FindEnemyDataByResourceName("slimePiece");
        var data = new EnemyData
        {
            id = -7153, name = "赫德分裂体", resourceName = HeldPieceResource, dungeonEnemyParams = "",
            lv = 1, hp = hp, breakGauge = 0, exp = 0, type = source.type, firstState = "{}",
            actionSets = new Il2CppStringArray(new[] { "noAct" }), actionSetAddValues = new Il2CppStructArray<int>(new[] { 0 }),
            stealItems = new Il2CppStringArray(0), addSectionWidth = source.addSectionWidth,
            baseActionConditions = new Il2CppStringArray(new[] { "None" }),
            baseActionConditionStatusCalcs = new Il2CppStringArray(new[] { "0" }),
            baseActionConditionOptions = new Il2CppStringArray(new[] { "0" }),
            shiftPosYX = source.shiftPosYX, shiftUIPosYX = source.shiftUIPosYX,
            chancePosXY = source.chancePosXY, effectPosXY = source.effectPosXY
        };
        data.InitData();
        return data;
    }

    private bool PrepareHeldSplit(int serial)
    {
        int cost = HeldRules.SplitCost(Number("partnerMaxHealth"));
        if (Number("partnerHealth") <= cost) return false;
        Write(HeldKey + "PiecePreviousSlot", Number(HeldKey + "PieceSlot"));
        Write(HeldKey + "PieceSlot", 0);
        Write(HeldKey + "PieceBattleSerial", Number(HeldKey + "BattleSerial"));
        Write(HeldKey + "PieceSpawnSerial", serial);
        Write(HeldKey + "PieceOwner", "partner");
        Write(HeldKey + "PieceCost", cost);
        Write(HeldKey + "PieceMaxHp", HeldRules.PieceHp(Number("partnerMaxHealth")));
        Write(HeldKey + "PieceLifestealTotal", 0);
        Write(HeldKey + "PieceRecoveryScheduled", 0);
        Write(HeldKey + "PieceConsumed", 0);
        Write(HeldKey + "PiecePending", 1);
        Write(HeldKey + "PiecePreviousCooldown", LastUsed(Card.HeldSplit));
        Write("partnerHealth", Number("partnerHealth") - cost);
        return true;
    }

    private void BindHeldSplit(int slot)
    {
        string enemy = "enemy" + slot;
        if (!Flag(HeldKey + "PiecePending") || Read(enemy + "ResourceName") != HeldPieceResource) return;
        Write(HeldKey + "PieceSlot", slot);
        foreach (string field in HeldPieceFields) Write(enemy + "RivalsHeld" + field, Number(HeldKey + "Piece" + field));
        Write(enemy + "RivalsHeldOwner", "partner");
        Write(enemy + "Health", Number(HeldKey + "PieceMaxHp"));
        Write(enemy + "MaxHealth", Number(HeldKey + "PieceMaxHp"));
        Write(enemy + "Break", 0); Write(enemy + "MaxBreak", 0);
        foreach (string state in new[] { "SharedHealthSub", "SharedHealthMain", "WeakPoint", "Block", "Dodge" }) SetState(enemy, state, 0);
        Write(enemy + "DontWinTarget", 1);
        Write(enemy + "Name", "赫德分裂体");
        Write(HeldKey + "PiecePending", 0);
    }

    private bool IsOwnedHeldSplit(string target) => IsHeldBattle && target.StartsWith("enemy", StringComparison.Ordinal) &&
        Read(target + "ResourceName") == HeldPieceResource && Read(target + "RivalsHeldOwner") == "partner" &&
        HeldPieceNumber(target, "SpawnSerial") > 0 && HeldPieceNumber(target, "BattleSerial") == Number(HeldKey + "BattleSerial");

    private void HandleHeldSplit(Command command, string script, int line)
    {
        if (!IsHeldBattle) return;
        if (smokeRoute == "priest" && Flag(HeldKey + "PiecePending") &&
            (script == "Action" && line is 578 or 1753 or 1815 or 1816 || script == "Battle" && line is 5388 or 5524 or 3469))
            LoggerInstance.Msg($"HELD SPAWN {script}:{line} target={Read("summonTarget")} action={Read("actionType")} max={Read("enemyMaxCount")} before={Read("enemyMaxCountBefore")} resource={Read("enemy" + Number("enemyMaxCount") + "ResourceName")}");
        if (script == "Battle" && line == 5524)
            for (int slot = Number("enemyMaxCountBefore") + 1; slot <= Number("enemyMaxCount"); slot++)
            {
                // Native slot numbers can be reused; a newly added enemy has no inherited owner.
                Write("enemy" + slot + "RivalsHeldOwner", "");
                BindHeldSplit(slot);
            }
        if (script == "Battle" && line == 3469 && Flag(HeldKey + "PiecePending"))
        {
            // An interrupted/failed summon must not silently consume HP or its cooldown.
            Write("partnerHealth", Math.Min(Number("partnerMaxHealth"), Number("partnerHealth") + Number(HeldKey + "PieceCost")));
            Write(UsedKey(Card.HeldSplit), Number(HeldKey + "PiecePreviousCooldown"));
            Write(HeldKey + "PiecePending", 0);
            int previous = Number(HeldKey + "PiecePreviousSlot");
            Write(HeldKey + "PieceSlot", previous);
            if (previous > 0)
                foreach (string field in HeldPieceFields) Write(HeldKey + "Piece" + field, HeldPieceNumber("enemy" + previous, field));
        }
        if (script != "Action") return;
        if (smokeRoute == "priest" && HeldSmokeCase == "consume" && Number("selectCommand") == (int)Card.HeldEating && line is 959 or 1307 or 1310 or 1741)
            LoggerInstance.Msg($"HELD EATING TRACE line={line} actor={Read("actionUserId")} target={Read("actionTargetId")} value={Read("actionValue")} temp={Read("temp")} HP={Read("partnerHealth")} stage={Read(HeldKey + "RewardStage")} hit={Read(HeldKey + "HitPiece")} count={Read("actionCountTemp")} attacks={GetCard(Card.HeldEating).attackCount}");
        if (line == 959)
        {
            bool direct = Read("actionUserId") == "partner" && IsOwnedHeldSplit(Read("actionTargetId")) &&
                RivalRules.IsDirectDamageType(Read("damageType")) && ActionCustomFunctions.IsAttackEffectAction(Read("actionType"));
            Write(HeldKey + "HitPiece", direct ? 1 : 0);
            if (direct) Write(HeldKey + "HitBeforeHp", Number(Read("actionTargetId") + "Health"));
        }
        if (line == 1307 && Flag(HeldKey + "HitPiece") && IsOwnedHeldSplit(Read("actionTargetId")) &&
            Read("actionUserId") == "partner" && RivalRules.IsDirectDamageType(Read("damageType")) && ActionCustomFunctions.IsAttackEffectAction(Read("actionType")))
        {
            if (Number(HeldKey + "RewardStage") == 0)
            {
                double.TryParse(Read("temp"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double limit);
                int life = limit > 0 && Number("actionValue") > 0 ? (int)Math.Ceiling(Math.Min(limit, Number("actionValue"))) : 0;
                string target = Read("actionTargetId");
                int total = HeldPieceNumber(target, "LifestealTotal") + life;
                WriteHeldPiece(target, "LifestealTotal", total);
                bool consume = Flag(HeldKey + "HitKilled") && HeldPieceNumber(target, "Consumed") == 0;
                int due = HeldRules.RecoveryDue(HeldPieceNumber(target, "Cost"), total, HeldPieceNumber(target, "RecoveryScheduled"),
                    consume, Flag(HeldKey + "HitPredation"), Number(HeldKey + "HitMaxHp"));
                Write(HeldKey + "RewardHeal", due);
                Write(HeldKey + "RewardStrength", consume ? HeldRules.ConsumeStrength(Number(HeldKey + "HitLevel")) : 0);
                WriteHeldPiece(target, "RecoveryScheduled", HeldPieceNumber(target, "RecoveryScheduled") + due);
                if (consume) WriteHeldPiece(target, "Consumed", 1);
                if (due == 0 && !consume)
                {
                    Write(HeldKey + "HitPiece", 0);
                    OverrideCondition(command, "false");
                    return;
                }
                Write(HeldKey + "RewardStage", 1);
            }
            OverrideCondition(command, "true");
        }
        if (line == 1310 && Number(HeldKey + "RewardStage") > 0)
            HeldSetCommand(command, "actionValue=rivalsHeldRewardHeal");
        if (line == 1741 && Number(HeldKey + "RewardStage") >= 2 && Read("actionTargetId") == "partner")
            HeldSetCommand(command, "z=0");
    }

    private void AfterHeldSplit(Command command, string script, int line)
    {
        if (!IsHeldBattle || script != "Action") return;
        if (line == 962 && Flag(HeldKey + "HitPiece") && Read("actionUserId") == "partner" && IsOwnedHeldSplit(Read("actionTargetId")) && RivalRules.IsDirectDamageType(Read("damageType")))
        {
            bool killed = Number(HeldKey + "HitBeforeHp") > 0 && Number(Read("actionTargetId") + "Health") <= 0;
            Write(HeldKey + "HitKilled", killed ? 1 : 0);
            Write(HeldKey + "HitPredation", HeldPredation ? 1 : 0);
            Write(HeldKey + "HitMaxHp", Number("partnerMaxHealth"));
            Write(HeldKey + "HitLevel", Number("partnerLv"));
        }
        if (line == 1741 && Read("actionTargetId") == "partner" && Number(HeldKey + "RewardStage") is 1 or 2)
        {
            // All writes run synchronously with the native HP-write completion callback.
            Write(HeldKey + "RewardStage", 2);
            int strength = Number(HeldKey + "RewardStrength");
            SetState("partner", "Strength", GetState("partner", "Strength") + strength);
            Write(HeldKey + "ConsumeStrength", Number(HeldKey + "ConsumeStrength") + strength);
            Write(HeldKey + "RewardStage", 3);
            if (strength > 0) ShowBattleFeedback($"吞噬分裂体\n本场力量 +{strength}");
        }
        if (line == 1317 && Number(HeldKey + "RewardStage") == 3) { Write(HeldKey + "RewardStage", 0); Write(HeldKey + "HitPiece", 0); }
    }
}
