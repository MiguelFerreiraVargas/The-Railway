# Otimização de renderização: análise e decisões

Medido na CenaPrincipal, no editor (Ryzen 5 5600GT + RX 5500 XT), em 7 pontos do mapa (estação, 5 casas e acampamento).
Para medir de novo, use o comando `perfdiag:principal` (relatório em `Temp/TheRailway/perf_principal.txt`).

## Como o projeto renderiza

- URP em Forward+, SRP Batcher ligado, render scale 0,4 (o visual PSX). A GPU desenha poucos pixels.
- Câmera ortográfica isométrica: vê uns 40 a 70 m ao redor do Cândido e olha de cima.
- SSAO ligado: todo objeto opaco é desenhado duas vezes (passe de profundidade/normais e passe de cor).
- Sem sombras em tempo real (nenhuma luz projeta sombra), 13 luzes em tempo real.
- Cerca de 1.900 MeshRenderers em cena, mais uns 2.300 de grama criados pelo `ProceduralVegetationSpawner`, que gera e destrói vegetação em chunks de 20 m num raio de 200 m.

## Onde ia o tempo (antes)

| O quê | Custo por quadro |
|---|---|
| CPU do jogo (FrameTiming, média) | 17,8 ms |
| Scripts (`Update`) | 8 a 13 ms |
| Montar e enviar draw calls | 4,5 a 5,3 ms |
| `ProceduralVegetationSpawner` (testa cada posição contra os 500 segmentos do trilho) | 1,6 a 6,9 ms |
| Draw calls perto da estação | 1.750 a 1.850 |

O gargalo é a CPU, não a GPU.

## O que foi feito

### 1. GPU Instancing da grama, por chunk (`InstanciaDeVegetacao`)

A grama era um GameObject com MeshRenderer por moita: ~600 visíveis perto da estação, que viravam mais de 1.100 draw calls (por causa dos dois passes).

Agora os objetos continuam existindo, e o gerador funciona igual. Só o desenho muda: os renderers da grama ficam desligados, e cada célula de 20 m é desenhada de uma vez com `Graphics.RenderMeshInstanced`. Só são enviadas as células que alguma câmera ativa vê.

Entra só o que é "só malha": Transform + MeshFilter + MeshRenderer, sem colisor, script ou filhos. As árvores (que têm filhos) continuam normais.

Para desligar, desmarque `ligado` no componente do objeto "Procedural Tree Spawner" (CenaPrincipal); os renderers voltam na hora.

Resultado:
- Teste A/B no mesmo quadro: batches 1.808 → 1.042.
- Imagem idêntica: diferença média de pixels 0,00 (comando `instanciatest`).

### 2. Chunks: geração da vegetação

`ProceduralVegetationSpawner.PertoDoSpline` agora consulta uma grade espacial dos segmentos do trilho, em vez de percorrer os 500 a cada tentativa. O resultado é exatamente o mesmo (mesmas posições e a mesma sequência aleatória).

Resultado: 1,6–6,9 ms → 0,2–0,9 ms, e somem os engasgos ao andar ou viajar de trem.

### 3. Chunks: culling dos trilhos (`RailPieceCulling`)

Ele escrevia `renderer.enabled` em todos os seus renderers a cada quadro. Agora só escreve quando o estado (perto/longe) muda. O comportamento é o mesmo.

### 4. LOD

Já existia: Mesh LOD (Unity 6.2) nos modelos pesados (locomotiva, vagão, casas, mercadinho, ruínas, postes, trilho).

Foi conferido que funciona: no mesmo quadro, LOD 0 forçado = 836 mil triângulos; automático = 608 mil (−27%). Nada a acrescentar.

### Resultado geral

CPU do jogo: 17,8 → 14,4 ms em média (−19%), medido com o profiler ligado no "depois", então o ganho real é um pouco maior.

## O que foi testado e NÃO ficou

### GPU Resident Drawer (instancing automático do Unity 6)

- Draw calls caíram muito (1.800 → 261), mas o quadro ficou **mais lento** (33–40 → 40–48 ms) e com travadas de até 4 s.
- Motivo: a grama nasce e é destruída o tempo todo, e o Resident Drawer re-registra cada objeto novo.
- Também faz `renderer.isVisible` sempre dar verdadeiro.
- Desligado (comando `otimizar:desligar`).

### Occlusion Culling (baked)

Não implementado, por três motivos:
- A câmera olha de cima, então quase nada esconde nada.
- As paredes e telhados ficam transparentes (`OcultarObstaculos`). O culling esconderia o que está atrás de uma parede que o jogador está vendo através.
- A vegetação é gerada em tempo de jogo, e o bake não a cobre.

Seria custo de bake e risco de objetos sumindo, sem ganho.

### Render Texture Cache

Não há câmera secundária renderizando a cada quadro. As fotos dos itens (`PainelDoItem`) e os ícones da roda de armas já são renderizados uma vez e guardados. Um cache de impostores para cenário distante não faz sentido numa câmera que só vê 40 a 70 m.

## Próximos ganhos possíveis (não feitos, para não mudar o que funciona)

- `Animal.Update` (0,5–2,4 ms), `ArmasDoJogador` (~1 ms) e `PlayerInteractor` (~0,7 ms) são os scripts mais caros que sobraram.
- `DestaqueItem` tem 260 instâncias com `Update` todo quadro. Poderia ser chamado só no item sob o mouse.
- O SSAO dobra todos os draw calls opacos. Desligá-lo nos níveis de qualidade mais baixos ajudaria PCs fracos, mas muda o visual.
