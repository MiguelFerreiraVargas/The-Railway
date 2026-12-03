using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Uma peça na tela do inventário: repassa mouse em cima, clique e arraste para a TelaMochila.</summary>
public class PecaDaMochila : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerEnterHandler, IPointerExitHandler
{
    internal TelaMochila tela;
    internal GradeDaMochila.Peca peca;

    public void OnPointerEnter(PointerEventData e) => tela.Entrou(peca);
    public void OnPointerExit(PointerEventData e) => tela.Saiu(peca);
    public void OnPointerClick(PointerEventData e) { if (!e.dragging) tela.Clicou(peca, e.button, e.position); }
    public void OnBeginDrag(PointerEventData e) { if (e.button == PointerEventData.InputButton.Left) tela.ComecouArraste(peca, e.position); }
    public void OnDrag(PointerEventData e) => tela.Arrastou(e.position);
    public void OnEndDrag(PointerEventData e) => tela.SoltouArraste(e.position);
}
