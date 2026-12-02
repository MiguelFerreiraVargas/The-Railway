using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>Uma peça na tela da mochila: repassa clique e arraste para a TelaMochila.</summary>
public class PecaDaMochila : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal TelaMochila tela;
    internal GradeDaMochila.Peca peca;

    public void OnPointerClick(PointerEventData e) { if (!e.dragging) tela.Clicou(peca); }
    public void OnBeginDrag(PointerEventData e) => tela.ComecouArraste(peca, e.position);
    public void OnDrag(PointerEventData e) => tela.Arrastou(e.position);
    public void OnEndDrag(PointerEventData e) => tela.SoltouArraste(e.position);
}
