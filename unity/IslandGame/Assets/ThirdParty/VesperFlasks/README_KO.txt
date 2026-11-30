VESPER FLASKS  •  황혼의 물약
Unity Canvas용 레이어형 물약 아이콘 6종

설치 및 미리보기
1. Unity Package Manager에서 Unity UI (com.unity.ugui)를 사용하는 프로젝트를 엽니다.
2. Assets > Import Package > Custom Package에서 VesperFlasks.unitypackage를 불러옵니다.
   소스 ZIP을 사용한다면 Assets/VesperFlasks 폴더와 Assets/VesperFlasks.meta를 프로젝트의 Assets로 복사합니다. 두 설치 방법 중 하나만 사용하면 됩니다.
3. Assets/VesperFlasks/Prefabs에서 원하는 병을 Canvas의 자식으로 놓습니다. 기본 크기는 128 × 128이며 정사각형 안에서 원래 비율을 유지합니다.
4. 샘플을 보려면 Samples/FlaskGallery.prefab을 Canvas 아래에 놓고 Play를 누릅니다.
   실제 프리팹 여섯 개를 3열로 배치하고, 6.5초마다 100% → 50% → 0% → 70% → 100%로 반복합니다. 개별 프리팹은 게임에서 호출할 때만 변합니다.

프리팹 선택
Life       체력  /  로즈 하트       둥근 석류빛 병
Mana       마나  /  문폴            월식 마개의 푸른 눈물병
Stamina    기력  /  브라이어워드    고리가 달린 이끼빛 육각병
Ward       보호  /  선신더          네 모서리를 감싼 호박빛 각병
Swiftness  신속  /  타이드글라스    물결처럼 굽은 청록빛 병
Focus      집중  /  바이올렛 비질   꽃받침에 놓인 자줏빛 약병

게임 코드에 연결
using UnityEngine;
using Vesper.UI;

public class PotionSlot : MonoBehaviour
{
    [SerializeField] private VesperFlask flask;

    public void Bind(int charges, int capacity)
    {
        flask.SetFillImmediate(capacity > 0 ? (float)charges / capacity : 0f);
    }

    public void OnChargesChanged(int charges, int capacity)
    {
        flask.SetCharges(charges, capacity);
    }
}

Inspector에서 Flask 필드에 해당 물약 프리팹 인스턴스를 연결합니다. 충전 횟수 대신 0~1 비율을 쓰는 게임은 SetFill(0.5f)처럼 호출합니다. 여러 번 연속 호출해도 표시 중인 높이에서 다음 값으로 이어집니다. Fill은 목표값이고 DisplayedFill은 화면에 보이는 비율입니다. 병은 표시 전용이므로 탭으로 물약을 쓰려면 바깥 슬롯의 Button에서 게임의 사용 함수를 호출합니다.

조절 항목
Drain Seconds       가득 찬 병 전체를 소비하는 시간. 기본 0.48초.
Refill Seconds      빈 병 전체를 충전하는 시간. 기본 0.95초.
Ripple Strength     소모·충전 직후 수면 흔들림. 0이면 잔물결의 동적 흔들림을 끕니다.
Hide When Empty    켜면 마지막 방울이 사라진 뒤 병 전체가 희미해지며 숨습니다. 충전을 시작하면 다시 나타납니다. 기본은 빈 병 표시입니다.
Fade Seconds       빈 병을 숨기거나 표시할 때의 전환 시간. 기본 0.18초.
Use Unscaled Time  켜면 timeScale이 0인 인벤토리에서도 애니메이션이 진행됩니다.
Chamber Bottom/Top 각 병 안쪽 높이에 맞춘 값입니다. 원본 아트를 교체할 때 조절합니다.

그림과 렌더링
각 물약의 Art 폴더에는 512 × 512 투명 PNG 네 장이 있습니다. Vessel은 빈 병과 금속, Liquid는 액체 무늬, Surface는 수면색과 안쪽 윤곽, Glass는 고정된 유리 반사입니다. 같은 크기와 피벗을 유지하면 각 레이어가 겹칩니다. Surface는 전체 액실 모양으로 저장되며 런타임에 얇은 띠로 표시됩니다. 기본 UI 머티리얼을 사용합니다. 별도 셰이더, Tween 플러그인, Animator 설정은 필요하지 않습니다.
Sprite Atlas를 별도로 구성할 경우 Full Rect를 유지하고 Allow Rotation과 Tight Packing을 끕니다. 소스 ZIP의 ReadyPNG 폴더에는 병마다 0·25·50·75·100% 상태를 합성한 단일 PNG가 들어 있습니다.
