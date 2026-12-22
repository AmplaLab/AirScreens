# AirScreens

**Telas virtuais em volta da cabeça no XREAL Air 2, no Windows.** · *Virtual screens around your head for the XREAL Air 2 on Windows.*

O Nebula para Windows foi descontinuado e o Air 2 virou "só uma tela a mais" no computador. O AirScreens cria até três
monitores de verdade no Windows e desenha eles no óculos, parados no ar: você vira a cabeça e vê a outra tela.

> Projeto independente, sem ligação com a XREAL. Testado só com o **XREAL Air 2** num notebook com Windows 11.

## O que faz

- **1, 2 ou 3 telas** em arco, ou uma **tela larga** (3840×1080). São monitores do Windows: o mouse, as janelas e a
  barra de tarefas funcionam nelas normalmente.
- **120 quadros por segundo no óculos**, sem rasgo, com o sensor de giro lido a 1000 vezes por segundo.
- **Tamanho, espaço entre telas, altura e curvatura** (de plana a curva em volta da cabeça), na janela de configurações
  e por atalhos.
- **Recentralizar** traz as telas para a frente, inclusive para cima e para baixo (deitado, por exemplo).
- Filtro contra a **tremedeira com música**: o som dos alto-falantes nas hastes vibra o sensor de giro.
- Óculos fora do rosto: as telas esperam **2 minutos**; depois saem e as janelas voltam para as telas normais.
- O arranjo dos monitores do Windows é guardado e **sempre restaurado** ao sair, mesmo se o programa cair.
- **Foto do óculos** (Ctrl+Alt+P) em Imagens\AirScreens: o que o olho vê e todas as telas de frente.
- Atalhos no **controle** (ROG Ally ou controle de Xbox): segure View + Menu e aperte A, B ou o direcional.

## Instalar

1. Baixe o `AirScreens_Setup_x.y.z.exe` em [Releases](../../releases) e rode. Ele já traz tudo (não precisa do .NET).
2. Se faltar o **driver de telas virtuais da Parsec** (gratuito, assinado pela Parsec), o instalador oferece baixar do
   site da Parsec e instalar. Pede administrador por causa disso.
3. Ligue o óculos numa porta USB-C com saída de vídeo, deixe o Windows em **Estender** (Win+P), ponha o óculos e
   fique parado olhando para a frente uns 2 segundos enquanto ele calibra.

## Atalhos

| Teclado | Controle (segurando View + Menu) | O que faz |
|---|---|---|
| Ctrl+Alt+0 | A | recentralizar |
| Ctrl+Alt+M | B | levar o mouse para a tela que você está olhando |
| Ctrl+Alt+↑ / ↓ | ↑ / ↓ | telas maiores / menores |
| Ctrl+Alt+→ / ← | → / ← | afastar / juntar as telas |
| Ctrl+Alt+P | | foto do óculos |
| Ctrl+Alt+Q | | sair |

Dois cliques no ícone perto do relógio abrem as **configurações**.

## Compilar

Precisa do .NET 10 SDK (Windows, x64).

```powershell
dotnet test tests\AirScreens.Tests
dotnet publish src\AirScreens.csproj -c Release -r win-x64 --self-contained true -o publish-instalador
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" installer\AirScreens.iss
```

Como funciona, em resumo: o driver da Parsec cria os monitores virtuais (`src/Vdd`), a Desktop Duplication copia a
imagem deles (`src/Render`), o sensor do óculos é lido por HID (`src/Imu`, `src/Tracking`) e o Direct3D 11 desenha as
telas na tela do próprio óculos, que é bloqueada para o mouse e para as janelas (`src/Input`).

## Contribuir

Testes com **outros óculos** (Air, Air 2 Pro, Air 2 Ultra, One), **outros computadores** e **tradução para o inglês**
são muito bem-vindos. Abra uma *issue* contando o modelo do óculos, o computador e o que aconteceu; o registro fica em
`%LOCALAPPDATA%\AirScreens\airscreens.log`.

---

### English

Windows tray app that turns the XREAL Air 2 into 1–3 head-tracked virtual monitors (or one 3840×1080 ultrawide) at
120 Hz, using the Parsec Virtual Display Driver, Desktop Duplication and Direct3D 11. Adjustable size, spacing, height
and curvature; recenter (yaw + pitch); speaker-vibration filter; display layout always restored on exit. The UI is in
Brazilian Portuguese for now — translations are welcome. Not affiliated with XREAL.

## Créditos / Credits

- Protocolo do sensor do óculos: [xrealAirLinuxDriver](https://github.com/TheJackiMonster/xrealAirLinuxDriver) (MIT).
- Interface do driver de telas virtuais: [parsec-vdd](https://github.com/nomi-san/parsec-vdd) (MIT); driver da
  [Parsec](https://parsec.app).
- Bibliotecas (lista completa e licenças em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)): [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (MIT),
  [HidSharp](https://www.zer7.com/software/hidsharp) (Apache 2.0).

## Licença

[MIT](LICENSE).
