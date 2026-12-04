using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Linha de opção no painel: "VOLUME          < 80% >".
/// Setas do teclado ou clique nas setinhas "<" e ">" mudam o valor, que é salvo na hora.
/// </summary>
public class OptionLine : MonoBehaviour, IMoveHandler, IPointerClickHandler, ISubmitHandler
{
    public enum Kind { Volume, Sensitivity, Fullscreen, FieldOfView }

    [SerializeField] private Kind kind;
    [SerializeField] private string title = "VOLUME";
    [SerializeField] private TMP_Text label;
    [SerializeField] private int titleWidth = 14;

    public event System.Action Changed;

    private void OnEnable()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (label != null)
            label.text = $"{title.PadRight(titleWidth)}< {ValueText()} >";
    }

    private string ValueText()
    {
        switch (kind)
        {
            case Kind.Volume: return $"{Mathf.RoundToInt(GameSettings.Volume * 100f)}%".PadLeft(4);
            case Kind.Sensitivity: return $"{GameSettings.Sensitivity:0.0}X".PadLeft(4);
            case Kind.FieldOfView: return $"{Mathf.RoundToInt(GameSettings.FieldOfView)}".PadLeft(4);
            default: return GameSettings.Fullscreen ? " SIM" : " NÃO";
        }
    }

    private void Step(int direction)
    {
        switch (kind)
        {
            case Kind.Volume:
                GameSettings.Volume = Mathf.Round(Mathf.Clamp01(GameSettings.Volume + 0.1f * direction) * 10f) / 10f;
                break;
            case Kind.Sensitivity:
                GameSettings.Sensitivity = Mathf.Round((GameSettings.Sensitivity + 0.1f * direction) * 10f) / 10f;
                break;
            case Kind.FieldOfView:
                GameSettings.FieldOfView = Mathf.Round(GameSettings.FieldOfView / 5f) * 5f + 5f * direction;
                break;
            default:
                GameSettings.Fullscreen = !GameSettings.Fullscreen;
                break;
        }

        Refresh();
        Changed?.Invoke();
    }

    public void OnMove(AxisEventData eventData)
    {
        if (eventData.moveDir == MoveDirection.Left) Step(-1);
        else if (eventData.moveDir == MoveDirection.Right) Step(+1);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        int lado = LadoDaSeta(eventData);
        if (lado != 0) Step(lado);
    }

    /// <summary>
    /// Qual setinha foi clicada: -1 no "<" (e à esquerda do valor), +1 no ">" (e à direita), 0 fora das duas
    /// (no título). Tela cheia troca clicando em qualquer setinha.
    /// </summary>
    private int LadoDaSeta(PointerEventData e)
    {
        if (label == null) return +1;
        label.ForceMeshUpdate();
        var info = label.textInfo;
        int menor = label.text.LastIndexOf('<'), maior = label.text.LastIndexOf('>');
        if (menor < 0 || maior < 0 || maior >= info.characterCount) return +1;
        var cam = e.pressEventCamera != null ? e.pressEventCamera : e.enterEventCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(label.rectTransform, e.position, cam, out var local)) return 0;
        float xMenor = (info.characterInfo[menor].bottomLeft.x + info.characterInfo[menor].topRight.x) * 0.5f;
        float xMaior = (info.characterInfo[maior].bottomLeft.x + info.characterInfo[maior].topRight.x) * 0.5f;
        float folga = Mathf.Max(24f, (xMaior - xMenor) * 0.25f);
        if (local.x < xMenor - folga) return 0;                 // no título: nada
        return local.x < (xMenor + xMaior) * 0.5f ? -1 : +1;    // metade do "<" diminui, metade do ">" aumenta
    }

    public void OnSubmit(BaseEventData eventData)
    {
        Step(+1);
    }
}
