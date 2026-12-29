using System.Collections.Generic;
using GameKit.Tables;

namespace ZooTycoon.Core
{
    // 설계 59 · 데이터-테이블-규칙 8.39: 우편함 편지(LetterTable.json 행). when이 되면 한 번 온다: start:<걸음 id>(걸음이 시작될 때) · done:<걸음 id>(다 됐을 때) · area:<곳 id>(들어갈 때).
    // from은 보낸 이(StringTable sender_<from> · 도장 그림 Sprites/Letters/<from>), lines는 StringTable id들(차례로), 읽으면 coins · item을 준다.
    // 규칙 예외: Newtonsoft 역직렬화에 setter가 필요하다.
    public sealed class LetterTable : Table<string>
    {
        public const string k_MillOrder = "mill_order";
        public const string k_WhenStart = "start";
        public const string k_WhenDone = "done";
        public const string k_WhenArea = "area";
        // 설계 59 ⓒ: 점원이 보내는 편지(걸음으로 오지 않고 ClerkRequests가 넣는다. 보낸 이는 점원 이름, lines의 {0} 이름 · {1} 사물)
        public const string k_WhenClerk = "clerk";

        public string When { get; set; }
        // 설계 67: start 편지는 이 걸음이 보이면 미리 보낸다. 건너뛰면 원래 when에 보낸다.
        public string EarlyStep { get; set; }
        public string From { get; set; }
        public List<string> Lines { get; set; } = new List<string>();
        public double Coins { get; set; }
        public string Item { get; set; }
        public int ItemCount { get; set; }
    }
}
