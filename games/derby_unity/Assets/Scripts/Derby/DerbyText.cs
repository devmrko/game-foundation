using System;
using System.Collections.Generic;
using GameFoundation.Core;

/// <summary>Korean labels and race commentary lines for the core's events.</summary>
public static class DerbyText
{
    public static string Style(string style)
    {
        switch (style)
        {
            case "Leader": return "도주";
            case "Stalker": return "선행";
            case "Midpack": return "선입";
            case "Closer": return "추입";
            default: return style;
        }
    }

    public static string Jockey(string style)
    {
        switch (style)
        {
            case "RailHugger": return "안쪽 고수";
            case "Patient": return "늦은 스퍼트";
            case "EarlyMover": return "이른 스퍼트";
            case "WideRunner": return "바깥 주행";
            default: return "균형";
        }
    }

    public static string Paddock(string hint)
    {
        return hint == "good" ? "좋음" : hint == "poor" ? "나쁨" : "보통";
    }

    public static string Margin(string code)
    {
        switch (code)
        {
            case "nose": return "코";
            case "head": return "머리";
            case "neck": return "목";
            case "half": return "반 마신";
            default: return code + "마신";
        }
    }

    private static int Int(Dictionary<string, object> p, string key)
    {
        return p.TryGetValue(key, out var v) ? Convert.ToInt32(v) : 0;
    }

    /// <summary>Commentary for an event, or null to stay quiet. hot marks decisive moments.</summary>
    public static string Line(GameEvent e, Func<int, string> name, out bool hot)
    {
        hot = false;
        var p = e.Payload;
        string Who(string key) => $"{Int(p, key)}번 {name(Int(p, key))}";
        switch (e.Type)
        {
            case "gate_open": return "출발했습니다!";
            case "slow_start": hot = true; return $"{Who("number")}, 출발이 늦었습니다.";
            case "lead_taken": return $"{Who("number")}가 선두로 나섭니다.";
            case "pace_called":
            {
                var pace = p.TryGetValue("pace", out var v) ? v as string : "average";
                return pace == "fast" ? "빠른 페이스! 뒤쪽 말들에게 기회가 옵니다."
                    : pace == "slow" ? "느린 페이스. 앞쪽 말들이 힘을 아끼고 있습니다."
                    : "평균 페이스로 흘러갑니다.";
            }
            case "blocked": hot = true; return $"{Who("number")}, 앞이 막혔습니다!";
            case "gap_opened": hot = true; return $"{Who("number")}, 틈을 찾았습니다!";
            case "fade": return $"{Who("number")}, 힘이 빠집니다.";
            case "stumble": hot = true; return $"{Who("number")}, 휘청입니다!";
            case "bump":
            {
                hot = true;
                var a = Int(p, "number");
                var b = Int(p, "other");
                return $"{a}번 {name(a)}와 {b}번 {name(b)}, 부딪혔습니다!";
            }
            case "fall": hot = true; return $"{Who("number")}, 넘어졌습니다! 경주를 마치지 못합니다.";
            case "lead_change":
                hot = Int(p, "tension") >= 75;
                return $"{Who("number")}가 {Int(p, "previous")}번을 제치고 선두!";
            case "duel":
            {
                var nums = p["numbers"] as List<object>;
                hot = true;
                var a = Convert.ToInt32(nums[0]);
                var b = Convert.ToInt32(nums[1]);
                return $"{a}번 {name(a)}와 {b}번 {name(b)}, 나란히 다툽니다!";
            }
            case "photo_finish":
            {
                var nums = p["numbers"] as List<object>;
                hot = true;
                return $"사진 판정! {nums[0]}번과 {nums[1]}번, {Margin(p["margin"] as string)} 차이.";
            }
            case "finish":
            {
                var place = Int(p, "place");
                if (place > 3) return null;
                hot = place == 1;
                return place == 1 ? $"{Who("number")}, 1착으로 들어옵니다!" : $"{place}착 {Who("number")}";
            }
            default: return null;
        }
    }
}
