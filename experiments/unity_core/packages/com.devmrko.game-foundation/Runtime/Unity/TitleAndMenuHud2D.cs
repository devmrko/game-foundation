#if UNITY_5_3_OR_NEWER
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
namespace GameFoundation.Unity
{
    public sealed class WebMenuActions
    {
        public Action OnOpenMultiplayer,OnQuickStart,OnResume,OnRestart,OnOpenSelect,OnOpenStory,OnOpenHelp,OnBackToTitle,OnBack,OnToggleMute,OnToggleSlotPolicy,OnCycleTouchMode,OnToggleFullscreen,OnOpenSettings;
        public Action<string> OnStartWithCharacter;
    }
    // Native game menus: one page at a time; scrolling body and fixed primary action.
    public sealed class TitleAndMenuHud2D
    {
        public readonly NativeUiSurface Surface;
        private string _key="";
        private int _chapter;
        private string _question;
        private Action _accept;
        public TitleAndMenuHud2D(Font font){Surface=new NativeUiSurface("GameMenuCanvas",font,true,200);}
        public void SetVisible(bool visible){if(!visible)_question=null;Surface.Visible(visible);}
        public void Invalidate(){_key="";}
        private Action Act(Action action)=>()=>{action?.Invoke();Invalidate();};
        private void Btn(Transform p,string text,Action a,bool primary=false){Surface.Button(p,text,Act(a),primary);}
        public void Draw(WebGameLifecycle2D life,Dictionary<string,object> state,Dictionary<string,Texture2D> sheets,WebMenuActions a)
        {
            SetVisible(true);
            NativeUiSurface.TextScale=life.TextScale;
            var key=$"{life.CurrentScreen}:{life.SelectedCharacter}:{life.Muted}:{life.MusicEnabled}:{life.MusicVolume}:{life.ReplaceSlotMode}:{life.TouchMode}:{life.TextScale}:{life.ReducedMotion}:{life.ShowHints}:{Screen.width}:{Screen.height}:{NativeUiSurface.Density}:{Screen.safeArea}:{_chapter}:{life.PlayCount}:{Screen.fullScreen}";
            if(key==_key)return;_key=key;
            if(life.CurrentScreen!=WebGameScreen.Paused)_question=null;
            if(_question!=null) { DrawConfirm(); return; }
            switch(life.CurrentScreen)
            {
                case WebGameScreen.Title:Title(life,sheets,a);break;
                case WebGameScreen.CharacterSelect:Select(life,sheets,a);break;
                case WebGameScreen.Help:Help(a);break;
                case WebGameScreen.Story:Story(a);break;
                case WebGameScreen.Paused:Pause(life,a);break;
                case WebGameScreen.Result:Result(life,state,a);break;
                case WebGameScreen.Settings:Settings(life,a);break;
            }
            Canvas.ForceUpdateCanvases();
            var primary=Surface.Safe.Find("PrimaryAction");
            var focus=primary!=null?primary.GetComponentInChildren<Button>():Surface.Safe.GetComponentInChildren<Button>();
            if(focus!=null && UnityEngine.EventSystems.EventSystem.current!=null)
                UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(focus.gameObject);
        }
        private RectTransform Page(string title,Action back,string primary=null,Action action=null)=>Surface.Page(title,back==null?null:Act(back),primary,action==null?null:Act(action));
        private void Section(Transform parent,string title,string body)
        {var card=Surface.Card(parent);Surface.Label(card,title,18,NativeUiSurface.Gold,true);Surface.Label(card,body);}
        private void Title(WebGameLifecycle2D life,Dictionary<string,Texture2D>s,WebMenuActions a)
        {
            var p=Page("",null);
            Surface.Safe.Find("Header").gameObject.SetActive(false);
            var cover=Resources.Load<Texture2D>(Surface.Portrait?"SixServants/seasons-vertical-v1":"SixServants/approved-concept-v1");
            if(cover!=null)NativeCoverArt.Add(Surface.Safe,cover,Surface.Portrait?new UnityEngine.Rect(0,.70f,1,.30f):new UnityEngine.Rect(0,0,1,1)).transform.SetAsFirstSibling();
            int shadeLayer=1;
            if(Surface.Portrait)
            {
                var figures=NativeUiSurface.Rect("TitleCharacters",Surface.Safe);figures.SetSiblingIndex(1);
                figures.anchorMin=new Vector2(.04f,.40f);figures.anchorMax=new Vector2(.96f,.90f);figures.offsetMin=figures.offsetMax=Vector2.zero;
                var row=figures.gameObject.AddComponent<HorizontalLayoutGroup>();row.childControlWidth=true;row.childControlHeight=true;row.childForceExpandWidth=true;row.childForceExpandHeight=true;
                foreach(string id in new[]{"stretch","stout"}) {
                    var texture=Resources.Load<Texture2D>("SixServants/"+id+"-run-v1");
                    if(texture!=null)Surface.PortraitImage(figures,texture,Mathf.Clamp(NativeUiSurface.LogicalSize.y*.32f,150,320));
                }
                shadeLayer=2;
            }
            NativeCoverArt.Shade(Surface.Safe,shadeLayer);
            var viewport=(RectTransform)p.parent;
            viewport.anchorMin=Vector2.zero;viewport.anchorMax=new Vector2(1,0);viewport.pivot=new Vector2(.5f,0);
            float inset=Mathf.Max(16f,(Screen.safeArea.width/NativeUiSurface.Density-960f)*.5f);
            float footer=16,height=Mathf.Min(NativeUiSurface.LogicalSize.y-32,334*life.TextScale);
            viewport.offsetMin=new Vector2(inset,footer);viewport.offsetMax=new Vector2(-inset,footer+height);
            NativeUiSurface.Image(viewport,new Color(.025f,.07f,.055f,.82f)).transform.SetAsFirstSibling();
            var title=Surface.Label(p,"여섯 하인",40,NativeUiSurface.Gold,true);title.alignment=TextAnchor.MiddleCenter;
            var name=Surface.Label(p,"사계절 경주",18,NativeUiSurface.Ink,false);name.alignment=TextAnchor.MiddleCenter;
            var modes=NativeUiSurface.Row(p);Btn(modes,"혼자 연습",a.OnQuickStart,true);Btn(modes,"친구와 경기",a.OnOpenMultiplayer);
            if(Surface.Portrait&&life.TextScale>1.25f){Btn(p,"캐릭터",a.OnOpenSelect);Btn(p,"이야기",a.OnOpenStory);Btn(p,"게임 방법",a.OnOpenHelp);}
            else {var row=NativeUiSurface.Row(p);Btn(row,"캐릭터",a.OnOpenSelect);Btn(row,"이야기",a.OnOpenStory);Btn(row,"게임 방법",a.OnOpenHelp);}
            var utility=NativeUiSurface.Row(p);Btn(utility,"설정",a.OnOpenSettings);Btn(utility,Screen.fullScreen?"창 모드":"전체화면",a.OnToggleFullscreen);

        }
        private void Select(WebGameLifecycle2D life,Dictionary<string,Texture2D>s,WebMenuActions a)
        {
            var p=Page("캐릭터 선택",a.OnBack,"이 캐릭터로 시작",()=>a.OnStartWithCharacter?.Invoke(life.SelectedCharacter));
            int columns=life.TextScale>1.25f?(Surface.Portrait?1:2):(Surface.Portrait?2:4);RectTransform row=null;
            for(int i=0;i<ServantsMenuContent.Ids.Length;i++)
            {
                if(i%columns==0)row=NativeUiSurface.Row(p);
                string id=ServantsMenuContent.Ids[i];Btn(row,ServantsMenuContent.Names[i]+(id==life.SelectedCharacter?" ✓":""),()=>life.SetSelectedCharacter(id),id==life.SelectedCharacter);
            }
            int idx=Array.IndexOf(ServantsMenuContent.Ids,life.SelectedCharacter);if(idx<0)idx=0;
            var portrait=Resources.Load<Texture2D>("SixServants/"+life.SelectedCharacter+"-run-v1");
            if(portrait!=null)Surface.PortraitImage(p,portrait,Surface.Portrait?260:210);
            Section(p,ServantsMenuContent.Names[idx],ServantsMenuContent.Descriptions[idx]);Section(p,"활용 방법",ServantsMenuContent.Tips[idx]);
        }
        private void Help(WebMenuActions a)
        {
            var p=Page("게임 방법",a.OnBack);
            Section(p,"1. 달리기","방향키로 이동합니다. 위쪽은 전진, 좌우는 함정 회피입니다. 모바일에서는 왼쪽 스틱을 움직이세요.");
            Section(p,"2. 상자 획득","상자를 지나면 자동으로 획득합니다. 개봉이 끝나면 아이템 칸에 모양과 이름이 나타납니다. 기본 보관 칸은 하나입니다.");
            Section(p,"3. 능력과 아이템","Z는 캐릭터 능력, X는 보관한 아이템입니다. 모바일에서는 오른쪽 화면 버튼을 누르세요. 물 필요·개봉 중·대기 시간은 버튼에 표시됩니다.");
            Section(p,"4. 승패","봄 → 여름 → 가을 → 겨울 → 다시 봄을 지나 먼저 결승선을 통과하면 승리합니다. 제한시간이 끝나면 더 멀리 간 주자가 승리합니다.");
            Section(p,"추격과 방어","앞 주자의 뒤를 따라가면 추격 가속이 충전됩니다. 보호막은 공격을 막고, 함정에 맞은 직후에는 잠시 연속 피격을 받지 않습니다.");
            Section(p,"메뉴","Esc는 일시정지/복귀, M은 효과음, R은 일시정지 메뉴를 엽니다. 도움말과 설정은 메뉴에서 다시 열 수 있습니다.");
        }
        private void Story(WebMenuActions a)
        {
            var p=Page("여섯 하인의 이야기",a.OnBack);
            var data=ServantsMenuContent.LoadStory();
            if(data?.chapters==null||data.chapters.Length==0){Section(p,"이야기를 불러오지 못했습니다.","게임 콘텐츠 연결을 확인해 주세요. 경주와 캐릭터 선택은 계속 사용할 수 있습니다.");return;}
            _chapter=Mathf.Clamp(_chapter,0,data.chapters.Length-1);
            Surface.Label(p,data.intro,18,NativeUiSurface.Muted);
            var row=NativeUiSurface.Row(p);var prev=Surface.Button(row,"‹ 이전",Act(()=>_chapter--));prev.interactable=_chapter>0;
            var next=Surface.Button(row,"다음 ›",Act(()=>_chapter++));next.interactable=_chapter<data.chapters.Length-1;
            Surface.Label(p,$"{_chapter+1} / {data.chapters.Length}장",16,NativeUiSurface.Gold);
            Section(p,data.chapters[_chapter].title,data.chapters[_chapter].body);
            Surface.Label(p,data.source,14,NativeUiSurface.Muted);
        }
        private void Pause(WebGameLifecycle2D life,WebMenuActions a)
        {
            var p=Page("일시정지",null,"계속하기",a.OnResume);
            Section(p,"경주가 잠시 멈췄습니다.","메뉴를 닫으면 같은 위치에서 계속합니다.");
            Btn(p,"게임 방법",a.OnOpenHelp);Btn(p,"설정",a.OnOpenSettings);
            Btn(p,"처음부터 다시 시작",()=>Confirm("진행 중인 경주를 처음부터 시작할까요?",a.OnRestart));
            Btn(p,"타이틀로 나가기",()=>Confirm("현재 경주를 종료하고 타이틀로 나갈까요?",a.OnBackToTitle));
        }
        private void Confirm(string question,Action accept) { _question=question; _accept=accept; Invalidate(); }
        private void DrawConfirm()
        {
            Action cancel=()=>{_question=null;Invalidate();};
            var p=Page("경주 종료 확인",cancel);
            Section(p,_question,"이번 경주의 진행 상황은 저장되지 않습니다.");
            Btn(p,"돌아가기",cancel,true);
            Btn(p,"진행 종료",()=>{var accept=_accept;_question=null;accept?.Invoke();});
        }
        private void Result(WebGameLifecycle2D life,Dictionary<string,object>s,WebMenuActions a)
        {
            var p=Page("경주 결과",a.OnBackToTitle,"다시 경주",a.OnRestart);
            string winner=s.TryGetValue("winner",out var w)?w?.ToString():"";
            string reason=s.TryGetValue("finish_reason",out var r)?r?.ToString():"";
            string heading=string.IsNullOrEmpty(winner)?"무승부":winner=="black"?"1위 · 승리":"2위 · 패배";
            var title=Surface.Label(p,heading,36,NativeUiSurface.Gold,true);title.alignment=TextAnchor.MiddleCenter;
            double seconds=Convert.ToDouble(s["time"]),gap=Convert.ToDouble(s["finish_gap"]);
            Section(p,reason=="timeout"?"제한시간 종료":"결승선 도착",$"경기 시간 {seconds:F1}초\n거리 차 {gap*.1:F1}m");
            if(reason=="timeout")Surface.Label(p,"제한시간까지의 진행 거리로 순위를 정했습니다.");
            else if(winner!="black"&&!string.IsNullOrEmpty(winner))Surface.Label(p,"상대가 먼저 도착했습니다. 내 주자는 실제 도착 시점의 위치에 남습니다.");
            if(life.LastRunWasNewBest)Section(p,"새 최고 승리 기록",$"{life.BestWinSeconds:F1}초");
            var row=NativeUiSurface.Row(p);Btn(row,"캐릭터 변경",a.OnOpenSelect);Btn(row,"타이틀로",a.OnBackToTitle);
        }
        private void Settings(WebGameLifecycle2D life,WebMenuActions a)
        {
            var p=Page("설정",a.OnBack);
            Section(p,"표시와 조작","설정은 이 기기에 저장합니다. 글자를 확대하면 본문을 위아래로 스크롤할 수 있습니다.");
            Btn(p,$"글자 크기  {life.TextScale:P0}",()=>life.CycleTextScale());
            Btn(p,life.ReducedMotion?"화면 흔들림  꺼짐":"화면 흔들림  켜짐",life.ToggleReducedMotion);
            Btn(p,$"터치 조작  {life.TouchModeLabel}",a.OnCycleTouchMode);
            Btn(p,life.Muted?"효과음  꺼짐":"효과음  켜짐",a.OnToggleMute);
            if(life.PreviousScreen!=WebGameScreen.Paused)Btn(p,life.ReplaceSlotMode?"아이템 보관  새 상자로 교체":"아이템 보관  한 칸",a.OnToggleSlotPolicy);
            Btn(p,life.MusicEnabled?"배경음악  켜짐":"배경음악  꺼짐",life.ToggleMusic);
            Btn(p,$"배경음악 음량  {life.MusicVolume:P0}",life.CycleMusicVolume);
        }
    }
}
#endif
