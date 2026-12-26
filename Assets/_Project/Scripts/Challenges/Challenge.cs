using System;
using System.Collections.Generic;
using BallisticSimulator.Data;

namespace BallisticSimulator.Challenges
{
    /// <summary>Un desafío que se cumple con un solo disparo.</summary>
    public class Challenge
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Goal;
        private readonly Func<ShotData, bool> _isMet;

        private Challenge(string id, string title, string goal, Func<ShotData, bool> isMet)
        {
            Id     = id;
            Title  = title;
            Goal   = goal;
            _isMet = isMet;
        }

        public bool IsMetBy(ShotData shot) => _isMet(shot);

        /// <summary>Desafíos disponibles, del más fácil al más difícil.</summary>
        public static readonly IReadOnlyList<Challenge> All = new[]
        {
            new Challenge("first-hit", "Primer impacto",
                "Golpeá la pared a 30 m o más.",
                s => s.ImpactHit && s.BoxDistanceM >= 30f),

            new Challenge("demolition", "Demolición",
                "Derribá 20 cajas con un solo tiro.",
                s => s.BoxesHit >= 20),

            new Challenge("lob", "Tiro de globo",
                "Acertá con el cañón a 60° o más.",
                s => s.ImpactHit && s.AngleDegrees >= 60f),

            new Challenge("light", "Peso pluma",
                "Derribá 10 cajas con una bala de 3 kg o menos.",
                s => s.BoxesHit >= 10 && s.BulletMassGrams <= 3000f),

            new Challenge("moon", "En la Luna",
                "Acertá con gravedad de 1,7 m/s² o menos y la pared a 80 m o más.",
                s => s.ImpactHit && s.Gravity <= 1.7f && s.BoxDistanceM >= 80f),

            new Challenge("long-shot", "Tiro largo",
                "Acertá a una pared a 120 m o más, con la bala a 60 m/s o menos.",
                s => s.ImpactHit && s.BoxDistanceM >= 120f && s.InitialVelocity <= 60f),
        };
    }
}
