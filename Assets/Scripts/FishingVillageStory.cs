using System;
using UnityEngine;

[Serializable]
public sealed class FishingStoryShot
{
    public string Title;
    public string Caption;
    public Texture2D Background;
    public AudioClip Music;
    public AudioClip Sound;
    public Color Tint = Color.white;
    [TextArea(2, 4)] public string[] Lines;
}

[Serializable]
public sealed class FishingStoryDialogue
{
    public string Id;
    public string QuestId;
    public bool Completion;
    [TextArea(2, 4)] public string[] Lines;
}

[CreateAssetMenu(fileName = "FishingVillageStory", menuName = "Fishing/Village Story")]
public sealed class FishingVillageStory : ScriptableObject
{
    public FishingStoryShot[] Prologue;
    public FishingStoryShot[] Epilogue;
    public AudioClip DialogueAdvance;
    public AudioClip QuestAccept;
    public AudioClip ChapterCue;
    public AudioClip LegendaryBite;
    public AudioClip LegendarySuccess;
    public AudioClip AdvancedLakeCue;
    public bool RequireLatestRodForLegendary = true;
    public FishingStoryDialogue[] QuestDialogue;

    [TextArea(2, 4)] public string[] VeteranGreeting = { "허허, 처음 보는 얼굴이군. 무슨 일로 찾아왔나?", "나|전설의 물고기를 잡아 빚을 갚고 싶습니다.", "전설의 물고기라… 나도 한때 녀석을 잡으려 수없이 도전했지.", "지금의 낚싯대로는 어렵네. 옆 연못에서 물고기 세 마리를 잡아오게." };
    [TextArea(2, 4)] public string[] MerchantGreeting = { "어서 오세요! 처음 보는 낚시꾼이네요.", "나|베테랑 어르신이 소개해 주셨습니다. 빚을 갚을 돈을 모으고 있어요.", "그러셨군요. 희귀한 물고기일수록 값을 높게 쳐드린답니다.", "옆 가게 앞에서 F를 눌러 상점을 열고, 물고기 다섯 마리를 팔아보세요." };
    [TextArea(2, 4)] public string[] FirstCatchReport = { "오호, 낡은 낚싯대로도 제법 하는군.", "물고기를 잡는 것만으로 빚을 갚을 수는 없겠지.", "광장에 있는 생선 상인에게 가져가게. 내가 소개했다고 하면 반갑게 맞아줄 걸세." };
    [TextArea(2, 4)] public string[] FirstSaleReport = { "벌써 다섯 마리를 파셨네요! 조금씩 모으다 보면 빚도 갚을 수 있을 거예요.", "하지만 같은 물고기만 잡아서는 오래 걸리겠죠.", "광장 아래 낚싯대 상점에서 더 좋은 장비를 마련해 보세요." };
    [TextArea(2, 4)] public string[] VeteranIdle = { "서두를 것 없네. 물가에 오래 앉아 있으면 작은 입질도 느껴지지.", "도감에 물고기를 기록해 두면 처음 만난 놈의 움직임도 기억나지.", "오늘은 물이 맑군. 연못 한 바퀴 돌아보는 것도 좋겠어." };
    [TextArea(2, 4)] public string[] MerchantIdle = { "희귀한 물고기라면 좋은 값을 쳐드릴게요.", "낚싯대를 바꿀 때는 가방의 장비 탭을 확인하세요.", "멀리 다녀오셨나요? 따뜻한 곳에서 잠깐 쉬어 가세요." };
    [TextArea(2, 4)] public string[] VeteranAfter = { "이젠 삶의 속도도 낚싯대 속도도 자네가 정하는 거야.", "좋아서 낚시하는 사람의 찌는 오래 보고 있어도 지루하지 않지." };
    [TextArea(2, 4)] public string[] MerchantAfter = { "언제든 다시 찾아오세요! 당신의 다음 낚시 이야기도 듣고 싶어요.", "이젠 잡은 물고기를 꼭 다 팔지 않아도 되겠네요. 마음에 드는 건 남겨 두세요." };

    [TextArea(2, 4)] public string[] VeteranMiddle = { "첫 연못의 물고기와 깊은 호수의 물고기는 저마다 저항하는 방식이 다르네.", "자네는 벌써 내가 긴 세월에 걸쳐 배운 것을 알아가고 있군." };
    [TextArea(2, 4)] public string[] MerchantMiddle = { "처음 오셨을 때와는 정말 달라지셨어요. 요즘 가져오시는 고기는 처음 보는 것들도 많아요.", "이 정도 실력이면 더 깊은 호수도 괜찮겠어요. 무리하지 말고 다녀오세요." };

    public FishingStoryDialogue FindDialogue(string questId, bool completion) =>
        QuestDialogue == null ? null : Array.Find(QuestDialogue, beat => beat != null && beat.QuestId == questId && beat.Completion == completion);

    public static FishingVillageStory Load()
    {
        FishingVillageStory story = Resources.Load<FishingVillageStory>("Data/FishingVillageStory");
        return story != null ? story : CreateInstance<FishingVillageStory>();
    }

    public static string NpcName(string id) =>
        id == EarlyGameQuestSystem.MerchantNpcId ? "생선 상인" : "베테랑 낚시꾼";
}
