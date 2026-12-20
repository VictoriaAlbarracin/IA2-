using TMPro;
using UnityEngine;

public class HunterDebugUI : MonoBehaviour
{
    [SerializeField] private Hunter _hunter;
    [SerializeField] private TMP_Text _debugText;

    private void LateUpdate()
    {
        if (_debugText == null)
            return;

        if (_hunter == null)
        {
            _debugText.text = "Hunter no disponible";
            return;
        }

        string info =
            "<b>HUNTER - GOAP DEBUG</b>\n\n" +

            "<color=#8BC34A>GOAL:</color>\n" +
            _hunter.DebugGoal + "\n\n" +

            "<color=#64B5F6>ACCION ACTUAL:</color>\n" +
            _hunter.DebugAction + "\n\n" +

            "<color=#FFCC80>PLAN GENERADO:</color>\n" +
            _hunter.DebugPlan + "\n\n" +

            "<b>COSTO TOTAL:</b> " +
            _hunter.DebugPlanCost + "\n\n" +

            "<b>ESTADO:</b> " +
            _hunter.DebugPlanStatus;

        if (_debugText.text != info)
            _debugText.text = info;
    }
}