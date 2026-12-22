#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;
namespace GameFoundation.Unity
{
    public static class ServantsMenuContent
    {
        public static readonly string[] Ids={"stretch","stout","listener","frost"};
        public static readonly string[] Names={"늘어나는 하인","저장하는 하인","귀 밝은 하인","온도 반전 하인"};
        public static readonly string[] Descriptions={
            "긴 보폭으로 직선에 강합니다. 능력을 쓰면 다리가 늘어나고 잠시 가속합니다.",
            "파란 물을 지나 물을 저장하세요. 능력을 쓰면 물을 뿜어 가속하고 뒤에 물웅덩이를 남깁니다.",
            "상자 속 소리로 강화와 방해를 구분합니다. 아이템 디버프에 면역이며, 가까운 상대 아이템과 함정을 감지합니다.",
            "여름에는 느리고 겨울에는 빠릅니다. 능력을 쓰면 둔화를 해제하고 잠시 가속합니다."};
        public static readonly string[] Tips={"겨울에는 속도가 조금 줄어듭니다.","물이 없으면 분사할 수 없습니다.","초록 +는 강화, 빨강 −는 방해입니다.","겨울 구간에서 추격 기회를 노리세요."};
        public static string Name(string kind){int i=Array.IndexOf(Ids,kind);return i>=0?Names[i]:kind;}
        public static string Item(string id)
        {switch(id){case "boost":return "질주";case "shield":return "보호막";case "sleep":return "잠의 마법";case "shrink":return "축소 마법";case "water":return "물웅덩이";default:return "아이템 없음";}}
        public static string Glyph(string id)
        {switch(id){case "boost":return "↑↑";case "shield":return "◇";case "sleep":return "Z";case "shrink":return "↘";case "water":return "≈";default:return "○";}}
        [Serializable] public sealed class Chapter{public string title;public string body;}
        [Serializable] public sealed class Story{public string title;public string intro;public string source;public Chapter[] chapters;}
        public static Story LoadStory()
        {var asset=Resources.Load<TextAsset>("SixServants/story");return asset==null?null:JsonUtility.FromJson<Story>(asset.text);}
    }
}
#endif
