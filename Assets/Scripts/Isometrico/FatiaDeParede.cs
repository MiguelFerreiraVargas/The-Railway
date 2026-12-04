using UnityEngine;

/// <summary>
/// Pedaço de uma parede/telhado de casa que foi cortado em blocos (ver FatiarCasas no editor). A transparência
/// (OcultarObstaculos) apaga só os blocos entre a câmera e o Cândido, com uma folga maior, como o corte do
/// Project Zomboid; o resto da casa fica sólido.
/// </summary>
[DisallowMultipleComponent]
public class FatiaDeParede : MonoBehaviour
{
}
