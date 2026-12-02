using System;
using System.Collections.Generic;
using UnityEngine;

namespace Reservoir
{
    /// <summary>Shared item metadata and the "use" rule for bag items (drinks, and the chemlight which is thrown).</summary>
    public static class RecoveryItems
    {
        public static string DisplayName(RecoveryItemType type) => type switch
        {
            RecoveryItemType.WaterBottle => "물병",
            RecoveryItemType.Bacchus => "박카스",
            RecoveryItemType.Vita500 => "비타500",
            RecoveryItemType.Chemlight => "케미라이트",
            _ => "회복 아이템"
        };

        /// <summary>What the quickbar key does with it ("[3] 키로 …").</summary>
        public static string UseVerb(RecoveryItemType type) => type == RecoveryItemType.Chemlight ? "꺾어서 던지기" : "사용";

        public static string Effect(RecoveryItemType type, float amount) => type switch
        {
            RecoveryItemType.WaterBottle => $"수분 +{amount:0}",
            RecoveryItemType.Chemlight => "괴물 유인",
            _ => $"체력 +{Mathf.RoundToInt(amount)}"
        };

        public static string Description(RecoveryItemType type) => type switch
        {
            RecoveryItemType.WaterBottle => "깨끗한 생수. 갈증을 해소해 수분량을 회복한다.",
            RecoveryItemType.Bacchus => "피로회복제. 마시면 체력을 회복한다.",
            RecoveryItemType.Vita500 => "비타민 음료. 마시면 체력을 조금 회복한다.",
            RecoveryItemType.Chemlight => "군용 화학발광봉(녹색). 꺾어서 흔든 뒤 던지면 초록빛을 낸다. 떨어진 뒤 잠시 동안, 근처에서 빛을 본 괴물이 그쪽으로 끌려간다.",
            _ => ""
        };

        public static Color IconColor(RecoveryItemType type) => type switch
        {
            RecoveryItemType.WaterBottle => new Color(.28f, .72f, 1f),
            RecoveryItemType.Bacchus => new Color(.62f, .32f, .12f),
            RecoveryItemType.Vita500 => new Color(1f, .55f, .12f),
            RecoveryItemType.Chemlight => new Color(.36f, 1f, .45f),
            _ => Color.gray
        };

        public static bool TryUse(RecoveryItemType type, float amount, PlayerHealth health,
            PlayerHydration hydration, out string result)
        {
            string name = DisplayName(type);
            switch (type)
            {
                case RecoveryItemType.WaterBottle:
                    if (hydration == null || !hydration.TryRestore(amount, out float water))
                    {
                        result = "수분량이 가득 차 있습니다.";
                        return false;
                    }
                    result = $"{name} 사용: 수분 +{water:0}";
                    return true;

                case RecoveryItemType.Bacchus:
                case RecoveryItemType.Vita500:
                    if (health == null || !health.TryRestoreHealth(Mathf.RoundToInt(amount), out int restored))
                    {
                        result = "체력이 가득 차 있거나 회복할 수 없습니다.";
                        return false;
                    }
                    result = $"{name} 사용: 체력 +{restored}";
                    return true;

                case RecoveryItemType.Chemlight:
                {
                    var owner = health != null ? health.gameObject : hydration != null ? hydration.gameObject : null;
                    if (owner == null) { result = "사용할 수 없습니다."; return false; }
                    var thrower = owner.GetComponent<ChemlightThrower>();
                    if (thrower == null) thrower = owner.AddComponent<ChemlightThrower>();
                    if (!thrower.Throw(out result)) return false;
                    return true;
                }

                default:
                    result = "사용할 수 없는 아이템입니다.";
                    return false;
            }
        }
    }

    [Serializable]
    public sealed class InventoryStack
    {
        public RecoveryItemType type;
        public float amount;
        public int count;
    }

    /// <summary>Slot-based bag for picked-up recovery items.</summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInventory : MonoBehaviour
    {
        public const int DefaultSlotCount = 8;
        public const int DefaultStackLimit = 5;

        [SerializeField, Min(1)] private int slotCount = DefaultSlotCount;
        [SerializeField, Min(1)] private int stackLimit = DefaultStackLimit;

        private readonly List<InventoryStack> slots = new List<InventoryStack>();
        private PlayerHealth health;
        private PlayerHydration hydration;

        public event Action Changed;
        /// <summary>An item went into the inventory / was consumed (sound and presentation hooks).</summary>
        public event Action<RecoveryItemType> ItemAdded, ItemUsed;
        public int SlotCount => slotCount;
        public int StackLimit => stackLimit;
        public IReadOnlyList<InventoryStack> Slots => slots;
        public int MaxItems => slotCount * stackLimit;

        private void Awake()
        {
            health = GetComponent<PlayerHealth>();
            hydration = GetComponent<PlayerHydration>();
        }

        public InventoryStack GetSlot(int index) => index >= 0 && index < slots.Count ? slots[index] : null;

        public int Count(RecoveryItemType type)
        {
            int total = 0;
            foreach (var stack in slots) if (stack.type == type) total += stack.count;
            return total;
        }

        public bool CanAdd(RecoveryItemType type, float amount) =>
            FindStack(type, amount) != null || slots.Count < slotCount;

        public bool TryAdd(RecoveryItemType type, float amount)
        {
            if (amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return false;
            var stack = FindStack(type, amount);
            if (stack != null) stack.count++;
            else if (slots.Count < slotCount) slots.Add(new InventoryStack { type = type, amount = amount, count = 1 });
            else return false;
            Changed?.Invoke();
            ItemAdded?.Invoke(type);
            return true;
        }

        public bool TryUse(int index, out string result)
        {
            var stack = GetSlot(index);
            if (stack == null)
            {
                result = "빈 슬롯입니다.";
                return false;
            }
            if (health == null) health = GetComponent<PlayerHealth>();
            if (hydration == null) hydration = GetComponent<PlayerHydration>();
            if (health != null && health.IsDead)
            {
                result = "사용할 수 없습니다.";
                return false;
            }
            if (!RecoveryItems.TryUse(stack.type, stack.amount, health, hydration, out result)) return false;
            var usedType = stack.type;
            stack.count--;
            if (stack.count <= 0) slots.RemoveAt(index);
            Changed?.Invoke();
            ItemUsed?.Invoke(usedType);
            return true;
        }

        /// <summary>Uses one item of the given type (the HUD quickbar's number keys).</summary>
        public bool TryUseType(RecoveryItemType type, out string result)
        {
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].type == type) return TryUse(i, out result);
            result = $"{RecoveryItems.DisplayName(type)}{(type == RecoveryItemType.Bacchus || type == RecoveryItemType.Chemlight ? "가" : "이")} 없습니다.";
            return false;
        }

        /// <summary>A pickup was drunk on the spot (no bag): raises <see cref="ItemUsed"/> for the drink sound.</summary>
        public void NotifyConsumed(RecoveryItemType type) => ItemUsed?.Invoke(type);

        public void Clear()
        {
            slots.Clear();
            Changed?.Invoke();
        }

        /// <summary>One entry per item unit, for saving.</summary>
        public void Capture(out int[] types, out float[] amounts)
        {
            var t = new List<int>();
            var a = new List<float>();
            foreach (var stack in slots)
                for (int i = 0; i < stack.count; i++)
                {
                    t.Add((int)stack.type);
                    a.Add(stack.amount);
                }
            types = t.ToArray();
            amounts = a.ToArray();
        }

        public void Restore(int[] types, float[] amounts)
        {
            slots.Clear();
            if (types != null && amounts != null)
                for (int i = 0; i < Mathf.Min(types.Length, amounts.Length); i++)
                {
                    if (!Enum.IsDefined(typeof(RecoveryItemType), types[i])) continue;
                    var type = (RecoveryItemType)types[i];
                    var stack = FindStack(type, amounts[i]);
                    if (stack != null) stack.count++;
                    else if (slots.Count < slotCount && amounts[i] > 0f)
                        slots.Add(new InventoryStack { type = type, amount = amounts[i], count = 1 });
                }
            Changed?.Invoke();
        }

        private InventoryStack FindStack(RecoveryItemType type, float amount)
        {
            foreach (var stack in slots)
                if (stack.type == type && Mathf.Approximately(stack.amount, amount) && stack.count < stackLimit)
                    return stack;
            return null;
        }
    }
}
