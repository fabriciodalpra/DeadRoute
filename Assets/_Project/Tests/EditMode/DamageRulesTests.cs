using DeadRoute.Combat;
using DeadRoute.Data;
using NUnit.Framework;
using UnityEngine;

namespace DeadRoute.Tests
{
    public class DamageRulesTests
    {
        private DifficultyData _easy;
        private DifficultyData _hard;
        private WeaponData _rifle;

        [SetUp]
        public void SetUp()
        {
            _easy = ScriptableObject.CreateInstance<DifficultyData>();
            _easy.EditorSetup("Facil", 0, 0.5f, 1f, 1f, false, 0.3f);
            _hard = ScriptableObject.CreateInstance<DifficultyData>();
            _hard.EditorSetup("Dificil", 2, 1.5f, 1f, 1f, true, 0.3f);
            _rifle = ScriptableObject.CreateInstance<WeaponData>();
            _rifle.EditorSetup(1, "Fuzil", WeaponCategory.PrecisionRifle, InventorySlot.Primary,
                100f, 1, 1, 2.5f, 0f, 1f, 40f, 0f, false, false, 5, 30, 2f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_easy);
            Object.DestroyImmediate(_hard);
            Object.DestroyImmediate(_rifle);
        }

        [Test]
        public void DanoDeInimigoEscalaPelaDificuldade()
        {
            Assert.AreEqual(5f, DamageRules.ScaleDamageToPlayer(10f, DamageSource.Enemy, _easy), 0.001f);
            Assert.AreEqual(15f, DamageRules.ScaleDamageToPlayer(10f, DamageSource.Enemy, _hard), 0.001f);
        }

        [Test]
        public void FogoAmigoDesligadoNoFacil()
        {
            Assert.AreEqual(0f, DamageRules.ScaleDamageToPlayer(50f, DamageSource.Player, _easy));
        }

        [Test]
        public void FogoAmigoAplicaMultiplicador()
        {
            Assert.AreEqual(15f, DamageRules.ScaleDamageToPlayer(50f, DamageSource.Player, _hard), 0.001f);
        }

        [Test]
        public void AmbienteNaoEscala()
        {
            Assert.AreEqual(10f, DamageRules.ScaleDamageToPlayer(10f, DamageSource.Environment, _hard), 0.001f);
        }

        [Test]
        public void PontoFracoMultiplicaODanoDaArma()
        {
            Assert.AreEqual(100f, DamageRules.WeaponDamage(_rifle, false), 0.001f);
            Assert.AreEqual(250f, DamageRules.WeaponDamage(_rifle, true), 0.001f);
        }

        [Test]
        public void EscalaDeVidaPorJogadores()
        {
            var normal = ScriptableObject.CreateInstance<DifficultyData>();
            Assert.AreEqual(1f, normal.EnemyHealthMultiplier(2), 0.001f);
            Assert.AreEqual(1.4f, normal.EnemyHealthMultiplier(4), 0.001f);
            Assert.AreEqual(1.4f, normal.EnemyHealthMultiplier(9), 0.001f);
            Object.DestroyImmediate(normal);
        }
    }
}
