using DeadRoute.Combat;
using NUnit.Framework;
using UnityEngine;

namespace DeadRoute.Tests
{
    /// <summary>Ponto fraco pelas costas (decisao D13).</summary>
    public class WeakPointRulesTests
    {
        [Test]
        public void TiroPorTrasContaComoPontoFraco()
        {
            // Alvo olha para +Z; bala viaja para +Z = vem das costas.
            Assert.IsTrue(WeakPointRules.IsBackHit(Vector3.forward, Vector3.forward, 120f));
        }

        [Test]
        public void TiroDeFrenteNaoConta()
        {
            Assert.IsFalse(WeakPointRules.IsBackHit(Vector3.back, Vector3.forward, 120f));
        }

        [Test]
        public void TiroDeLadoForaDoConeNaoConta()
        {
            Assert.IsFalse(WeakPointRules.IsBackHit(Vector3.right, Vector3.forward, 120f));
        }

        [Test]
        public void TiroDiagonalDentroDoConeConta()
        {
            var diagonal = Quaternion.Euler(0f, 50f, 0f) * Vector3.forward; // 50 graus < 60 (metade de 120)
            Assert.IsTrue(WeakPointRules.IsBackHit(diagonal, Vector3.forward, 120f));
        }

        [Test]
        public void AnguloZeroDesligaACostas()
        {
            Assert.IsFalse(WeakPointRules.IsBackHit(Vector3.forward, Vector3.forward, 0f));
        }

        [Test]
        public void AlturaDaDirecaoEIgnorada()
        {
            Assert.IsTrue(WeakPointRules.IsBackHit(new Vector3(0f, 0.5f, 1f), new Vector3(0f, -0.3f, 1f), 120f));
        }
    }
}
