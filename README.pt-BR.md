# AirScreens

**Telas virtuais em volta da cabeça no XREAL Air 2, no Windows.** · [English](README.md)

O Nebula para Windows foi descontinuado e o Air 2 virou "só uma tela a mais" no computador. O AirScreens cria até três
monitores de verdade no Windows e desenha eles no óculos, parados no ar: você vira a cabeça e vê a outra tela.

> Projeto independente, sem ligação com a XREAL. Testado só com o **XREAL Air 2**, num notebook com Windows 11 e num **ROG Xbox Ally**.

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
- Atalhos no **controle** (ROG Ally ou controle de Xbox): segure View + Menu e aperte um botão; todas as funções estão no controle.

## Instalar

1. Baixe o `AirScreens_Setup_x.y.z.exe` em [Releases](../../releases) e rode. Ele já traz tudo (não precisa do .NET).
2. Se faltar o **driver de telas virtuais da Parsec** (gratuito, assinado pela Parsec), o instalador oferece baixar do
   site da Parsec e instalar. Pede administrador por causa disso.
3. Ligue o óculos numa porta USB-C com saída de vídeo, deixe o Windows em **Estender** (Win+P), ponha o óculos e
   fique parado olhando para a frente uns 2 segundos enquanto ele calibra.

## Atalhos

No ROG Ally (modo Gamepad), dois toques em um botão de trás (M1/M2) recentralizam. Para os outros atalhos, dê um toque no
botão de trás, solte e aperte o botão da tabela em até 3 segundos. Nos ajustes (tamanho, distância, altura, curvatura e modo) um toque atrás vale
para vários apertos seguidos.

| Teclado | Controle (segurando View + Menu, ou depois de um toque atrás) | O que faz |
|---|---|---|
| Ctrl+Alt+0 | A | recentralizar |
| Ctrl+Alt+M | B | levar o mouse para a tela que você está olhando |
| Ctrl+Alt+↑ / ↓ | ↑ / ↓ | telas maiores / menores |
| Ctrl+Alt+→ / ← | → / ← | afastar / juntar as telas |
| Ctrl+Alt+P | Y | foto do óculos |
| Ctrl+Alt+Q | apertar o analógico direito | sair |
| | X | usar só o óculos (liga / desliga) |
| | RB / LB | próximo modo / modo anterior |
| | RT / LT | telas mais altas / mais baixas |
| | apertar o analógico esquerdo | curvatura |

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

## Idioma

O programa fala **português e inglês**: segue o idioma do Windows, e dá para trocar na janela de configurações.

## Contribuir

Testes com **outros óculos** (Air, Air 2 Pro, Air 2 Ultra, One), **outros computadores** e **outros idiomas**
são muito bem-vindos. Abra uma *issue* contando o modelo do óculos, o computador e o que aconteceu; o registro fica em
`%LOCALAPPDATA%\AirScreens\airscreens.log`.

## Créditos / Credits

- Protocolo do sensor do óculos: [xrealAirLinuxDriver](https://github.com/TheJackiMonster/xrealAirLinuxDriver) (MIT).
- Interface do driver de telas virtuais: [parsec-vdd](https://github.com/nomi-san/parsec-vdd) (MIT); driver da
  [Parsec](https://parsec.app).
- Bibliotecas (lista completa e licenças em [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)): [Vortice.Windows](https://github.com/amerkoleci/Vortice.Windows) (MIT),
  [HidSharp](https://www.zer7.com/software/hidsharp) (Apache 2.0).

## Licença

[MIT](LICENSE).
