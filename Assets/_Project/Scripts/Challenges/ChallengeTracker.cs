using System;
using BallisticSimulator.Core;
using BallisticSimulator.Data;
using UnityEngine;

namespace BallisticSimulator.Challenges
{
    /// <summary>Revisa cada disparo manual contra los desafíos y recuerda los cumplidos.</summary>
    public class ChallengeTracker : MonoBehaviour
    {
        private const string KeyPrefix = "challenge-";

        /// <summary>Se dispara la primera vez que se cumple un desafío.</summary>
        public event Action<Challenge> OnCompleted;

        public static bool IsCompleted(Challenge challenge) => PlayerPrefs.GetInt(KeyPrefix + challenge.Id, 0) == 1;

        public static int CompletedCount
        {
            get
            {
                int count = 0;
                foreach (Challenge challenge in Challenge.All)
                    if (IsCompleted(challenge)) count++;
                return count;
            }
        }

        private void Start() => SimulationManager.Instance.OnShotCompleted += Evaluate;

        private void OnDestroy()
        {
            if (SimulationManager.Instance != null) SimulationManager.Instance.OnShotCompleted -= Evaluate;
        }

        private void Evaluate(ShotData shot)
        {
            if (SimulationManager.Instance.IsBatchRunning) return;

            foreach (Challenge challenge in Challenge.All)
            {
                if (IsCompleted(challenge) || !challenge.IsMetBy(shot)) continue;
                PlayerPrefs.SetInt(KeyPrefix + challenge.Id, 1);
                PlayerPrefs.Save();
                OnCompleted?.Invoke(challenge);
            }
        }
    }
}
