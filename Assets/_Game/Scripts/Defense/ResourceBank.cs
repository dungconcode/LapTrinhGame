using System;
using System.Collections.Generic;
using Underlab.Core;
using UnityEngine;

namespace Underlab.Defense
{
    public class ResourceBank : MonoBehaviour
    {
        private readonly int[] balances = new int[Enum.GetValues(typeof(ResourceType)).Length];
        public int Balance(ResourceType type) => balances[(int)type];
        private void OnEnable() => GameEvents.ResourcesDeposited += Deposit;
        private void OnDisable() => GameEvents.ResourcesDeposited -= Deposit;
        private void Start() { foreach (ResourceType t in Enum.GetValues(typeof(ResourceType))) GameEvents.RaiseBankChanged(t, Balance(t)); }
        private void Deposit(ResourceType type, int count)
        {
            if (count <= 0) return;
            balances[(int)type] += count;
            GameEvents.RaiseBankChanged(type, Balance(type));
        }
        public bool Spend(ResourceType type, int count)
        {
            if (count < 0 || Balance(type) < count) return false;
            balances[(int)type] -= count;
            GameEvents.RaiseBankChanged(type, Balance(type));
            return true;
        }

        internal int[] CaptureBalances() => (int[])balances.Clone();

        internal void RestoreBalances(int[] counts)
        {
            Array.Copy(counts, balances, balances.Length);
            foreach (ResourceType type in Enum.GetValues(typeof(ResourceType)))
                GameEvents.RaiseBankChanged(type, Balance(type));
        }

        internal bool TrySpendBatch(IReadOnlyDictionary<ResourceType, int> costs, Action commitBeforeNotifications)
        {
            foreach (var cost in costs)
                if (cost.Value < 0 || Balance(cost.Key) < cost.Value) return false;

            foreach (var cost in costs)
                balances[(int)cost.Key] -= cost.Value;

            commitBeforeNotifications();
            foreach (var cost in costs)
                GameEvents.RaiseBankChanged(cost.Key, Balance(cost.Key));
            return true;
        }
    }
}
