using UnityEngine;

public class MobStageManager : MonoBehaviour
{
    public int remainingMobs = 3;
    public BoatSequence boat; // Inspector에서 Wood_Boat 연결

    public void OnMobKilled()
    {
        remainingMobs--;
        if (remainingMobs <= 0 && boat != null)
        {
            boat.CallBoatToShore(); // 보트가 강가로 이동 시작
        }
    }
}