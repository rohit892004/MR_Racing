using System.Text;
using NUnit.Framework;
using RoomRacer.Online;

namespace RoomRacer.Tests
{
    public sealed class QrCodeTests
    {
        [TestCase("roomracer:192.168.1.23:7777:012345")]
        [TestCase("roomracer:mumbai.example.com:7777:112233")]
        public void ATicketSaysWhereTheRoomIs(string text)
        {
            Assert.IsTrue(RoomTicket.Read(text, out string address, out int port, out int code));
            Assert.AreEqual(text, RoomTicket.Write(address, port, code));
        }

        [TestCase("https://example.com")]
        [TestCase("roomracer:192.168.1.23:7777")]
        [TestCase("roomracer:192.168.1.23:70000:123456")]
        [TestCase("roomracer:192.168.1.23:7777:0")]
        [TestCase("roomracer:192.168.1.23/x:7777:123456")]
        [TestCase("roomracer::7777:123456")]
        public void OtherCodesAreNotTickets(string text) => Assert.IsFalse(RoomTicket.Read(text, out _, out _, out _));

        [Test]
        public void BiggerTextsMakeBiggerCodes()
        {
            Assert.AreEqual(21, QrCode.Make("roomracer").GetLength(0));
            Assert.AreEqual(29, QrCode.Make("roomracer:192.168.1.23:7777:012345").GetLength(0));
            Assert.AreEqual(41, QrCode.Make(new StringBuilder().Append('x', 106).ToString()).GetLength(0));
            Assert.IsNull(QrCode.Make(new StringBuilder().Append('x', 107).ToString()));
        }
    }
}
