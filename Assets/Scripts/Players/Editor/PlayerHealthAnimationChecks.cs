using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

public static class PlayerHealthAnimationChecks
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Require(bool value, string message) { if (!value) throw new Exception(message); }
    private static object Call(object target, string name) => target.GetType().GetMethod(name, Private).Invoke(target, null);

    public static string CheckHealth()
    {
        Require(!Application.isPlaying, "Run health checks in edit mode");
        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var root = new GameObject("Temporary equipment health check");
            SceneManager.MoveGameObjectToScene(root, preview);
            var stats = root.AddComponent<PlayerStats>();
            Call(stats, "Awake");
            var health = root.AddComponent<PlayerHealth>();
            Call(health, "Awake"); Call(health, "OnEnable");
            var gear = root.AddComponent<EquipmentManager>();
            typeof(EquipmentManager).GetField("playerStats", Private).SetValue(gear, stats);
            var item = AssetDatabase.LoadAssetAtPath<Item>(EquipmentExpansionBuilder.EquipmentPath(
                EquipmentDiscipline.Hunting, EquipmentRarity.Common, EquipmentSlotType.Chest));
            Require(item != null && item.equipmentBonus.maxHealth > 0, "Health equipment missing");
            float originalMax = health.Maximum;
            float bonus = item.equipmentBonus.maxHealth;
            var wearing = new Item[4]; wearing[(int)item.equipmentSlot] = item;
            int damaged = 0, died = 0;
            health.Damaged += _ => damaged++;
            health.Died += () => died++;
            gear.RestoreEquipment(wearing);
            Require(Mathf.Approximately(health.Current, originalMax + bonus), "Full health did not increase on equip");
            gear.RestoreEquipment(null);
            health.RestoreHealth(originalMax - 20f);
            for (int i = 0; i < 3; i++)
            {
                gear.RestoreEquipment(wearing);
                Require(Mathf.Approximately(health.Current, originalMax - 20f + bonus), "Damaged health did not increase");
                gear.RestoreEquipment(null);
                Require(Mathf.Approximately(health.Current, originalMax - 20f), "Repeated equip healed missing health");
            }
            gear.RestoreEquipment(wearing);
            wearing[(int)item.equipmentSlot] = EquipmentEnhancement.Get(item, 3);
            gear.RestoreEquipment(wearing);
            Require(Mathf.Approximately(health.Current, originalMax - 20f + bonus * 1.3f), "Enhancement delta incorrect");
            stats.SetModifier("Unrelated stat", new StatValues { meleeDamage = 5 });
            Require(Mathf.Approximately(health.Current, originalMax - 20f + bonus * 1.3f), "Unrelated stat changed health");
            health.RestoreHealth(1f); gear.RestoreEquipment(null);
            Require(health.Current == 1f && !health.IsDead, "Unequip killed player");
            health.RestoreHealth(0.25f);
            stats.SetModifier("Unrelated stat", new StatValues { meleeDamage = 6 });
            Require(health.Current == 0.25f, "Unrelated stat healed fractional health");
            health.RestoreHealth(0f); gear.RestoreEquipment(wearing);
            Require(health.IsDead && health.Current == 0f, "Equip revived dead player");
            health.RestoreHealth(37f); // Save restores health after equipment.
            stats.SetModifier("Unrelated stat", new StatValues { meleeDamage = 7 });
            Require(health.Current == 37f && damaged == 0 && died == 0, "Restore or health events changed");
            return "PASS: full/damaged equip, unequip, repeated equip, +3 upgrade, unrelated stats, low health, death and save restore.";
        }
        finally { EditorSceneManager.ClosePreviewScene(preview); }
    }

    public static string CheckHeavyAnimation()
    {
        var manager = Manager.Instance;
        Require(Application.isPlaying && manager != null && manager.CanAct && !manager.isAttacking,
            "Run animation check in idle gameplay");
        var controller = manager.player.GetComponent<PlayerController>();
        var animator = manager.player.GetComponent<Animator>();
        var attack = manager.player.GetComponentInChildren<PlayerAttack>();
        var settings = InputSystem.settings;
        var focus = settings.editorInputBehaviorInPlayMode;
        var background = settings.backgroundBehavior;
        var oldInput = (Vector2)typeof(PlayerController).GetField("moveInput", Private).GetValue(controller);
        var oldDirection = (Vector2)typeof(PlayerController).GetField("lastMoveDirection", Private).GetValue(controller);
        float oldAttackX = animator.GetFloat("AttackX"), oldAttackY = animator.GetFloat("AttackY");
        Keyboard keyboard = null;
        IEnumerator routine = null;
        try
        {
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>("Heavy animation regression");
            routine = (IEnumerator)Call(attack, "HeavyRoutine");
            Require(routine.MoveNext() && manager.isAttacking, "Heavy attack did not start");
            float attackX = animator.GetFloat("AttackX"), attackY = animator.GetFloat("AttackY");
            void Move(KeyboardState state, Vector2 expected, string animation)
            {
                InputSystem.QueueStateEvent(keyboard, state); InputSystem.Update();
                Call(controller, "Update");
                Require(animator.GetBool("IsMoving") == (expected != Vector2.zero)
                    && animator.GetFloat("MoveX") == expected.x && animator.GetFloat("MoveY") == expected.y,
                    "Movement animation stale during attack recovery");
                Require(animator.GetFloat("AttackX") == attackX && animator.GetFloat("AttackY") == attackY,
                    "Movement changed attack direction");
                for (int i = 0; i < 40; i++) animator.Update(0.05f);
                Require(animator.GetCurrentAnimatorStateInfo(0).IsName(animation), "Expected " + animation + " after attack clip");
                Require(manager.isAttacking, "Animation check accidentally removed cooldown");
            }
            Move(new KeyboardState(Key.W), Vector2.up, "Walk");
            Move(new KeyboardState(Key.D), Vector2.right, "Walk");
            Move(new KeyboardState(), Vector2.zero, "Idle");
            Require(animator.GetFloat("LastMoveX") == 1 && animator.GetFloat("LastMoveY") == 0,
                "Idle faced the previous movement direction");
            return "PASS: actual heavy attack, up/right movement and stop during recovery; Walk/Idle transitions; independent attack direction and cooldown.";
        }
        finally
        {
            (routine as IDisposable)?.Dispose();
            manager.isAttacking = false;
            animator.ResetTrigger("DoAttack");
            animator.SetFloat("AttackX", oldAttackX); animator.SetFloat("AttackY", oldAttackY);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            settings.editorInputBehaviorInPlayMode = focus; settings.backgroundBehavior = background;
            typeof(PlayerController).GetField("moveInput", Private).SetValue(controller, oldInput);
            typeof(PlayerController).GetField("lastMoveDirection", Private).SetValue(controller, oldDirection);
            Call(controller, "UpdateAnimation");
            animator.Play(oldInput == Vector2.zero ? "Idle" : "Walk", 0, 0f);
        }
    }
}
