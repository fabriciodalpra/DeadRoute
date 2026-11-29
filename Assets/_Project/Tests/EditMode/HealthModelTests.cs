using DeadRoute.Player;
using NUnit.Framework;

namespace DeadRoute.Tests
{
    /// <summary>Regras de vida, caido e reviver (GDD seções 4 e 5).</summary>
    public class HealthModelTests
    {
        // 100 HP, decai 1/s, sangra 30 s, caido aguenta 100 de dano, revive com 30, 2 quedas antes da morte.
        private static HealthModel NewModel() => new HealthModel(new HealthModel.Config(100f, 1f, 30f, 100f, 30f, 2));

        [Test]
        public void ComecaComVidaCheia()
        {
            var m = NewModel();
            Assert.AreEqual(100f, m.Health);
            Assert.AreEqual(LifeState.Alive, m.State);
        }

        [Test]
        public void DanoConsomePrimeiroAVidaTemporaria()
        {
            var m = NewModel();
            m.TakeDamage(50f);
            m.AddTemporary(40f);
            m.TakeDamage(30f);
            Assert.AreEqual(50f, m.Health, 0.001f);
            Assert.AreEqual(10f, m.TemporaryHealth, 0.001f);
        }

        [Test]
        public void VidaTemporariaNaoPassaDoMaximo()
        {
            var m = NewModel();
            m.TakeDamage(20f);
            m.AddTemporary(40f);
            Assert.AreEqual(100f, m.Total, 0.001f);
        }

        [Test]
        public void VidaTemporariaDecaiComOTempo()
        {
            var m = NewModel();
            m.TakeDamage(50f);
            m.AddTemporary(40f);
            m.Tick(10f);
            Assert.AreEqual(30f, m.TemporaryHealth, 0.001f);
            m.Tick(100f);
            Assert.AreEqual(0f, m.TemporaryHealth, 0.001f);
            Assert.AreEqual(50f, m.Health, 0.001f);
        }

        [Test]
        public void ChegarAZeroDerrubaENaoMata()
        {
            var m = NewModel();
            Assert.IsTrue(m.TakeDamage(120f));
            Assert.AreEqual(LifeState.Downed, m.State);
            Assert.AreEqual(1, m.Downs);
            Assert.AreEqual(30f, m.BleedOutRemaining, 0.001f);
        }

        [Test]
        public void CaidoSangraAteMorrer()
        {
            var m = NewModel();
            m.TakeDamage(100f);
            Assert.IsFalse(m.Tick(29f));
            Assert.IsTrue(m.Tick(1.5f));
            Assert.AreEqual(LifeState.Dead, m.State);
        }

        [Test]
        public void DanoEmCaidoEncurtaOSangramento()
        {
            var m = NewModel();
            m.TakeDamage(100f);
            m.TakeDamage(50f); // metade da capacidade = metade dos 30 s
            Assert.AreEqual(15f, m.BleedOutRemaining, 0.001f);
            m.TakeDamage(60f);
            Assert.AreEqual(LifeState.Dead, m.State);
        }

        [Test]
        public void ReviverVoltaComVidaTemporaria()
        {
            var m = NewModel();
            m.TakeDamage(100f);
            Assert.IsTrue(m.Revive());
            Assert.AreEqual(LifeState.Alive, m.State);
            Assert.AreEqual(30f, m.Total, 0.001f);
            Assert.AreEqual(1f, m.Health, 0.001f);
        }

        [Test]
        public void VidaTemporariaDoReviverNaoMataAoDecair()
        {
            var m = NewModel();
            m.TakeDamage(100f);
            m.Revive();
            m.Tick(1000f);
            Assert.AreEqual(LifeState.Alive, m.State);
            Assert.AreEqual(1f, m.Health, 0.001f);
        }

        [Test]
        public void TerceiraQuedaSemAtaduraMata()
        {
            var m = NewModel();
            m.TakeDamage(100f); m.Revive();
            m.TakeDamage(100f); m.Revive();
            Assert.IsTrue(m.OnLastLife);
            m.TakeDamage(100f);
            Assert.AreEqual(LifeState.Dead, m.State);
        }

        [Test]
        public void AtaduraZeraAsQuedas()
        {
            var m = NewModel();
            m.TakeDamage(100f); m.Revive();
            m.TakeDamage(100f); m.Revive();
            m.HealPermanent(60f);
            Assert.AreEqual(0, m.Downs);
            Assert.IsFalse(m.OnLastLife);
            m.TakeDamage(200f);
            Assert.AreEqual(LifeState.Downed, m.State);
        }

        [Test]
        public void MortoNaoRecebeCuraNemDano()
        {
            var m = NewModel();
            m.TakeDamage(100f);
            m.Tick(31f);
            m.HealPermanent(50f);
            m.AddTemporary(40f);
            Assert.IsFalse(m.TakeDamage(10f));
            Assert.IsFalse(m.Revive());
            Assert.AreEqual(0f, m.Total);
        }
    }
}
