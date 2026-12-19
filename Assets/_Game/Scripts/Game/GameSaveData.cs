using System;
using Underlab.Core;
using Underlab.Mining;
using UnityEngine;

namespace Underlab.Game
{
    [Serializable]
    public sealed class GameSaveData
    {
        public const int CurrentVersion = 1;
        public int version;
        public string scene;
        public int width, depth, seed;
        public float terrainSurfaceY;
        public Cell[] terrain;
        public Drop[] drops;
        public Vector2 playerPosition, playerVelocity;
        public float playerHp, playerOxygen, faintTime;
        public int domeHp, domeMaxHp;
        // Số phát khiên mái vòm còn lại. -1 = save cũ chưa có trường này => khiên đầy.
        public int shieldCharges = -1;
        public int[] bank, carried, ammunition;
        public Upgrade[] shopLevels, miningLevels;
        public int turretDamageLevel, turretRotationLevel, bombs;
        public AmmoType selectedAmmo;
        public bool liftUnlocked, hasLift;
        public Vector2 liftPosition;
        public float labOxygen;
        public int labTutorialStage;
        public bool hasCompletedCraftingTutorial;
        public int wave;
        public float remaining;
        public GamePhase phase;

        [Serializable]
        public struct Cell
        {
            public int x, y;
            public TerrainCell tile;
        }

        [Serializable]
        public struct Drop
        {
            public Vector2 position, velocity;
            public ResourceType resource;
            public int amount;
            public float pickupDelay, leaveDistance;
        }

        [Serializable]
        public struct Upgrade
        {
            public string id;
            public int level;
        }
    }
}
