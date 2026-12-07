/// SPDX-License-Identifier: BSD-3-Clause
/// SPDX-FileCopyrightText: Silicon Laboratories Inc. https://www.silabs.com
using NUnit.Framework;
using ZWave.BasicApplication.Operations;
using ZWave.CommandClasses;

namespace BasicApplicationTests.Security
{
    [TestFixture]
    public class KexReportNlsSupportTests
    {
        [Test]
        public void ApplyJoiningKexNlsSupport_SetsBit3_LeavesNlsAlphaClear_EchoKeepsTheBit()
        {
            var cmd = new COMMAND_CLASS_SECURITY_2.KEX_REPORT();
            cmd.properties1 = new COMMAND_CLASS_SECURITY_2.KEX_REPORT.Tproperties1()
            {
                requestCsa = 1
            };

            SetLearnModeS2Operation.ApplyJoiningKexNlsSupport(cmd);

            Assert.AreEqual(0x0A, (byte)cmd.properties1);

            cmd.properties1.echo = 1;
            COMMAND_CLASS_SECURITY_2.KEX_REPORT echoed = (byte[])cmd;
            byte echoedProperties = echoed.properties1;

            Assert.AreEqual(0x0B, echoedProperties);
            Assert.AreEqual((byte)1, echoed.properties1.echo);
            Assert.AreEqual((byte)1, echoed.properties1.requestCsa);
            Assert.AreEqual((byte)0, (byte)((echoedProperties >> 2) & 0x01));
            Assert.AreEqual((byte)1, (byte)((echoedProperties >> 3) & 0x01));
        }

        [Test]
        public void KexReportAdvertisesNlsSupport_ReadsBit3_IgnoresNlsAlpha()
        {
            var withSupport = new COMMAND_CLASS_SECURITY_2.KEX_REPORT();
            withSupport.properties1 = (byte)0x0A;

            Assert.IsTrue(AddNodeS2Operation.KexReportAdvertisesNlsSupport(withSupport));

            var alphaOnly = new COMMAND_CLASS_SECURITY_2.KEX_REPORT();
            alphaOnly.properties1 = (byte)0x04;

            Assert.IsFalse(AddNodeS2Operation.KexReportAdvertisesNlsSupport(alphaOnly));
            Assert.IsFalse(AddNodeS2Operation.KexReportAdvertisesNlsSupport(null));
        }

        [Test]
        public void KexReportWithoutNlsSupport_KeepsBit3Clear()
        {
            var cmd = new COMMAND_CLASS_SECURITY_2.KEX_REPORT();
            cmd.properties1 = new COMMAND_CLASS_SECURITY_2.KEX_REPORT.Tproperties1()
            {
                requestCsa = 0
            };

            Assert.AreEqual(0x00, (byte)cmd.properties1);
        }
    }
}
