#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace GameFoundation.Unity
{
    public sealed class RaceHudActions
    {
        public Action<string> OnSelectCharacter;
        public Action OnRestart,OnSkillPressed,OnItemPressed,OnToggleSlotPolicy,OnToggleMute,OnPausePressed;
    }
    public sealed class RaceHud2D
    {
        private readonly NativeUiSurface _ui;
        private Text _rank,_clock,_message,_countdown,_skillText,_itemText;
        private Button _skill,_item;
        private Image _itemIcon;
        public float ItemPulse;
        public Vector2 InventoryAnchor=>_ui.AnchorOf(_item!=null?_item.transform:null);
        private string _layout;
        public bool TouchControlsVisible;
        public RaceHud2D(Font font){_ui=new NativeUiSurface("RaceHudCanvas",font,false,100);}
        public void SetVisible(bool yes){_ui.Visible(yes);}
        private RectTransform Panel(string name,Vector2 min,Vector2 max,Vector2 size,Vector2 pos)
        {
            var r=NativeUiSurface.Rect(name,_ui.Safe);r.anchorMin=min;r.anchorMax=max;r.pivot=(min+max)*.5f;r.sizeDelta=size;r.anchoredPosition=pos;
            var image=r.gameObject.AddComponent<Image>();image.color=NativeUiSurface.Pine*.95f;image.raycastTarget=false;
            NativeUiSurface.Column(r,12,6);return r;
        }
        private void Build(RaceHudActions actions)
        {
            NativeUiSurface.Clear(_ui.Safe);
            var menu=NativeUiSurface.Rect("PauseButton",_ui.Safe);menu.anchorMin=menu.anchorMax=new Vector2(0,1);menu.pivot=new Vector2(0,1);menu.anchoredPosition=new Vector2(12,-12);menu.sizeDelta=new Vector2(96,Mathf.Max(52,40*NativeUiSurface.TextScale));
            NativeUiSurface.Column(menu,0,0);_ui.Button(menu,"Ⅱ 메뉴",()=>actions.OnPausePressed?.Invoke());
            float rankWidth=Mathf.Min(240*NativeUiSurface.TextScale,Mathf.Max(156,NativeUiSurface.LogicalSize.x-140));
            var top=Panel("CompactRank",Vector2.one,Vector2.one,new Vector2(rankWidth,30+60*NativeUiSurface.TextScale),new Vector2(-12,-12));
            _clock=_ui.Label(top,"",14);_rank=_ui.Label(top,"",16,NativeUiSurface.Gold,true);
            var bottom=Panel("Actions",Vector2.zero,new Vector2(1,0),new Vector2(-24,TouchControlsVisible?30+22*NativeUiSurface.TextScale:30+Mathf.Max(52,48*NativeUiSurface.TextScale+24)+22*NativeUiSurface.TextScale),new Vector2(0,TouchControlsVisible?42+Mathf.Max(132,100*NativeUiSurface.TextScale):12));
            if(!TouchControlsVisible)
            {
                var buttons=NativeUiSurface.Row(bottom);
                _skill=_ui.Button(buttons,"능력",()=>actions.OnSkillPressed?.Invoke(),true);_skillText=_skill.GetComponentInChildren<Text>();
                _item=_ui.Button(buttons,"아이템",()=>actions.OnItemPressed?.Invoke());_itemText=_item.GetComponentInChildren<Text>();_itemIcon=NativeUiSurface.ButtonIcon(_item,ServantsItemArt.Get(""));
            }
            else {_skill=null;_item=null;}
            _message=_ui.Label(bottom,"",16);_message.alignment=TextAnchor.MiddleCenter;
            var center=NativeUiSurface.Rect("Countdown",_ui.Safe);center.anchorMin=center.anchorMax=new Vector2(.5f,.65f);center.sizeDelta=new Vector2(240,110);
            _countdown=_ui.Label(center,"",64,NativeUiSurface.Gold,true);NativeUiSurface.Stretch(_countdown.rectTransform);_countdown.alignment=TextAnchor.MiddleCenter;
        }
        public void Draw(Dictionary<string,object> state,string selectedKind,bool replaceSlotMode,bool sfxMuted,double boxOpenSeconds,
            InteractionFeedback2D feedback,Camera cam,Vector3 playerWorldPos,Vector3 botWorldPos,float animClock,
            Func<double,double,Vector3> toWorld,Func<string,string> seasonName,Func<string,string> itemName,RaceHudActions actions)
        {
            SetVisible(true);string key=$"{Screen.width}:{Screen.height}:{TouchControlsVisible}:{NativeUiSurface.TextScale}:{NativeUiSurface.Density}:{Screen.safeArea}";
            if(_layout!=key){_layout=key;Build(actions);}
            var racers=(Dictionary<string,object>)state["racers"];var me=(Dictionary<string,object>)racers["black"];var rival=(Dictionary<string,object>)racers["white"];
            double x=Convert.ToDouble(me["x"]),other=Convert.ToDouble(rival["x"]),len=Convert.ToDouble(state["length"]);
            _clock.text=$"{Math.Max(0,Convert.ToDouble(state["duration"])-Convert.ToDouble(state["time"])):F0}초";
            _rank.text=x>=other?$"1  나 {x/len:P0}\n2  상대 {other/len:P0}":$"1  상대 {other/len:P0}\n2  나 {x/len:P0}";
            double cd=Convert.ToDouble(me["cooldown"]),opening=Convert.ToDouble(me["opening"]),count=Convert.ToDouble(state["countdown"]);
            bool water=selectedKind=="stout"&&!(bool)me["water"],active=count<=0&&!(bool)state["finished"];
            string item=(string)me["item"];
            if(_skill!=null){_skill.interactable=active&&!water&&cd<=0;_skillText.text="Z · 능력\n"+(water?"물 필요":cd>0?$"{cd:F1}초":"준비");}
            if(_item!=null){_item.interactable=active&&opening<=0&&!string.IsNullOrEmpty(item);_itemIcon.sprite=ServantsItemArt.Get(item);
                var outline=_item.GetComponent<Outline>();outline.enabled=ItemPulse>0;outline.effectColor=NativeUiSurface.Gold;
                _itemText.text=opening>0?$"상자 개봉 {opening:F1}초":$"X · {ServantsMenuContent.Item(item)}";}
            _message.text=feedback.Banner;
            _countdown.text=count>0?Math.Ceiling(count).ToString():"";
        }
    }
}
#endif
