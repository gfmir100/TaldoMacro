# Taldo Macro

Recriação do **TinyTask 1.77** com as funções do original e as melhorias pedidas:
velocidades **1,5x / 2,5x** (e outras), **pausa/continua** e uma nova forma de
**detecção de imagem**: durante a gravação, pressione **F9** sobre o alvo para
capturar um pequeno trecho da tela e gravar um clique baseado nessa imagem.

O aplicativo é um único `TaldoMacro.exe` (portátil, sem instalador), feito para
Windows com .NET Framework 4.8 (já incluído no Windows 10/11).

---

## Atalhos padrão

| Ação | Tecla |
|---|---|
| Iniciar / parar gravação | **F12** |
| Reproduzir / pausar / continuar | **F8** |
| Capturar imagem no cursor (durante a gravação) | **F9** |
| Parada de emergência | **Pause** ou **Scroll Lock** |
| Atalhos extras herdados do original | **Ctrl+Shift+Alt+R** (gravar) e **Ctrl+Shift+Alt+P** (reproduzir) |
| Teclas F1–F12 durante a gravação | **Não são gravadas** (reservadas para os atalhos do app) |

Todos os atalhos de gravação, reprodução e captura podem ser trocados no menu
(botão direito → **Atalhos**). Se dois atalhos entrarem em conflito, o programa
avisa e não aplica a troca.

---

## Como usar

1. Execute `TaldoMacro.exe`. Uma barra compacta aparece (arraste pela área vazia
   para mover; a posição fica salva).
2. **F12** inicia a gravação. O status mostra `REC` e o tempo.
3. Faça as ações normalmente: movimentos, cliques, roda do mouse e teclado são
   gravados com os tempos.
4. Para um clique por imagem: posicione o cursor sobre o alvo e pressione
   **F9**. O clique por imagem é gravado ali. Se você também clicar no local
   logo em seguida, esse clique físico é incorporado (não duplica). Um clique
   sem F9 é um clique normal.
5. **F12** encerra a gravação.
6. **F8** reproduz. **F8** novamente pausa/continua. **Pause** ou **Scroll Lock**
   param imediatamente.
7. Botão direito na barra abre o menu: velocidade, repetições, detecção de
   imagem, teclado virtual, arquivos, atalhos, imagem da barra e exportação
   para EXE.

Cliques na própria barra não são gravados. Durante a gravação a barra não rouba
o foco da janela alvo.

---

## Teclado virtual (OSK)

O app entende cliques no **Teclado Virtual do Windows** (`C:\Windows\System32\osk.exe`)
e grava a **tecla** em vez do clique.

- Para gravar: **F12**, abra **Teclado virtual → Abrir Teclado Virtual (OSK)**,
  clique na tecla desejada (ex.: **Esc**) e pare com **F12**.
- O status mostra algo como **`OSK: Escape -> tecla`**.
- Na reprodução a tecla é enviada direto; **não precisa manter o OSK aberto**.
- Funciona para Esc, Enter, Tab, Espaço, Backspace, Delete, Insert,
  Home/End, Page Up/Down, setas, letras, dígitos e símbolos.
- **F1–F12 não são gravadas**, nem pelo teclado físico nem pelo OSK: ficam
  reservadas para os atalhos do app.
- Shift/Ctrl/Alt do OSK não geram passo; use o teclado físico. O estado Shift
  do OSK é aplicado à próxima tecla quando o OSK mostra o símbolo.
- Para testar sem gravar: **Teclado virtual → Testar tecla Esc** ou
  **Ctrl+Shift+Alt+E** com o alvo em foco.
- O OSK e o macro usam a mesma injeção (`SendInput` com scan code); com o alvo
  em foco, o macro reproduz o mesmo efeito.

---

## Barra de tarefas

O app aparece na barra de tarefas com o ícone e o nome **Taldo Macro**. Clique
com o botão direito no botão da barra → **Fechar janela** encerra o app (salvando
as configurações). A barra flutuante continua sempre no topo e não rouba o foco
da janela alvo.

---

## Melhorias em relação ao original

- **Velocidade**: presets `0,5x`, `1x`, **`1,5x`**, `2x`, **`2,5x`**, `4x`, `8x`
  e valor personalizado de 0,1x a 100x (o original ia de 1 a 100).
- **Pausa real**: F8 pausa no meio da reprodução e continua de onde parou.
- **Captura de imagem por tecla (F9)**: nada é capturado automaticamente em
  cada clique; você decide quando marcar um clique por imagem, apertando F9
  antes do clique.
- **Ajustes de imagem**: tamanho do trecho, tolerância, tempo de espera,
  busca local primeiro e comportamento quando a imagem não é encontrada.
- **Barra de progresso** e status detalhado (`REC`, `PLAY`, `PAUSADO`, eventos,
  velocidade e repetição).
- **Teclado virtual (OSK)**: cliques nas teclas do `osk.exe` viram comandos de
  teclado na reprodução, sem depender do OSK aberto.
- **Barra de tarefas**: botão com ícone/nome e opção de fechar.
- **Instância única**, DPI aware e sem roubo de foco.
- **Exportação para EXE** com a gravação embutida (o EXE se reproduz sozinho ao
  abrir, com a velocidade e as repetições escolhidas).

---

## Detecção de imagem

- **F9** captura um trecho de `24`, `32` (padrão), `40`, `48` ou `64` px em volta
  do cursor (o cursor não aparece na imagem, o que é bom para a busca).
- O F9 **já grava o clique por imagem** no local capturado. Se você clicar no
  mesmo local logo em seguida (até ~1,2 s), esse clique físico é **incorporado**
  e não vira um segundo clique. Clique sem F9 = clique normal na posição
  gravada.
- O clique gravado usa a **posição relativa** dentro do trecho. Assim, se a
  imagem for encontrada deslocada, o clique acontece no lugar certo.
- Na reprodução:
  1. procura primeiro perto do local gravado (≈400 px, mais rápido);
  2. se não achar, procura na tela inteira;
  3. tenta de novo por até **5 s** (ajustável de 0 a 120 s);
  4. usa **correlação cruzada normalizada** em escala de cinza (tolera pequenas
     mudanças de brilho); precisão padrão de **85%** (50–99%).
- Se não encontrar:
  - **Aguardar imagem (padrão)**: continua procurando até a imagem aparecer,
    clica e segue para a próxima etapa. A barra mostra `AGUARDANDO IMAGEM` e o
    tempo de espera; `Pause`/`Scroll Lock` param imediatamente;
  - **Pular o clique**;
  - **Parar a reprodução**.
  A espera configurada vale para *Pular* e *Parar*; no modo **Aguardar** ela é
  ignorada (a espera é ilimitada).
- Dicas: capture regiões com detalhes (ícones, textos, bordas), evite áreas
  animadas, piscando ou com o cursor em cima. O casamento é na mesma escala
  (não há rotação/zoom).

---

## Arquivos e formatos

- `TaldoMacro.ini` — configurações (posição da barra, atalhos, velocidade,
  repetições, opções de imagem, imagem da barra). Fica ao lado do EXE.
- `*.mtrec` — gravação do Taldo Macro (formato binário próprio).
- **Exportar EXE autônomo** — copia o player e anexa a gravação; o novo EXE
  abre já reproduzindo. Não requer arquivos auxiliares.

As gravações do TinyTask original (`*.rec`) **não** são compatíveis: o formato
original é compactado de forma proprietária. Para migrar, grave novamente ou
use o exportador do próprio Taldo Macro.

---

## Atualizações e publicação no GitHub

O app tem um verificador de atualizações integrado:

- menu **Atualizações → Verificar agora**;
- **Verificar ao iniciar** (no máximo uma vez a cada 24 h, com aviso discreto);
- **Configurar repositório...** — já vem com `gfmir100/TaldoMacro`; troque se
  usar outro repositório;
- **Abrir página de releases**.

Ele consulta a última Release pública no GitHub, compara a versão da tag com a
versão do EXE e mostra as notas, com botões para baixar/abrir a release. O
repositório precisa ser **público** para a consulta sem token.

A publicação também está automatizada:

- `release.ps1 -Version 1.2.3` atualiza a versão, compila, cria a tag `v1.2.3`
  e envia para o GitHub;
- o workflow `.github/workflows/release.yml` compila no GitHub Actions e cria a
  Release com `TaldoMacro.exe` + ZIP.

Passo a passo completo em **[README-GITHUB.md](README-GITHUB.md)**.

---

## Licenças (30 dias)

O Taldo Macro exige uma licença assinada (RSA-2048/SHA-256). A licença fica em
`%APPDATA%\TaldoMacro\license.key` e pode ser colada no app na primeira execução
ou em **Licença...** no menu.

**Guia completo de gerenciamento:** **[GUIA-LICENCAS.md](GUIA-LICENCAS.md)**.

**Jeito mais fácil (dois cliques):** abra a pasta e execute **`Gerar-Licenca.cmd`**;
informe o nome e os dias. O **código da licença** é copiado para a área de
transferência (o `.key` fica como backup). Cole o código na conversa/e-mail para
o cliente. Para ver o histórico, execute **`Listar-Licencas.cmd`**.

> O código tem ~600 caracteres porque inclui a assinatura RSA. O `.key` contém
> exatamente o mesmo texto; enviar o código dispensa o arquivo.

**Emitir localmente** (recomendado; não expõe a chave na internet):

```powershell
.\manage-licenses.cmd new -Name "Cliente" -Days 30
```

O gerenciador cria o `.key`, registra no controle local
(`Documents\TaldoMacro-licenses\issued.json`) e mostra ID/validade. Envie o
arquivo ao cliente; ele cola o conteúdo no app.

Para listar, validar e revogar:

```powershell
.\manage-licenses.cmd list
.\manage-licenses.cmd validate -File "caminho\license.key"
.\manage-licenses.cmd revoke -Id "<id>"   # depois commit/push ou workflow
```

Também é possível usar diretamente o assinador:

```powershell
powershell -ExecutionPolicy Bypass -File tools\sign-license.ps1 `
  -Name "Cliente" -Days 30 -OutFile "cliente.key"
```

**Emitir pelo GitHub Actions**:

1. **Actions → Issue license → Run workflow** (nome, dias, ID opcional, dev);
2. baixe o artifact `taldomacro-license`;
3. envie o `license.key` ao cliente;
4. opcional: `.\manage-licenses.cmd import -File license.key` para registrar.

O workflow precisa do secret **`LICENSE_PRIVATE_KEY`** com o XML da chave
privada (Settings → Secrets and variables → Actions). A chave privada está em
`C:\Users\Administrator\Documents\TaldoMacro-keys\license-private.xml` — **não
commite** e faça backup. A chave pública já está embutida no app.

**Revogar**:

- **Actions → Revoke license → Run workflow** com o ID da licença; ou
- edite `licenses/revoked.json` e faça commit.

O app consulta a lista pela **API de conteúdo do GitHub** (fresca) e guarda um
cache; sem internet ele usa o último cache. A revogação é aplicada na próxima
abertura. Para desfazer: `manage-licenses.ps1 unrevoke -Id <id>` e publique.

**Proteção anti-engenharia-reversa**:

O app bloqueia localmente se detectar depurador ou ferramentas de análise
(dnSpy, ILSpy, IDA, Ghidra, x64dbg, WinDbg, Cheat Engine, Scylla, HxD etc.),
grava o bloqueio em `%APPDATA%\TaldoMacro\tamper.flag` e mostra o ID da licença.
Use esse ID no workflow de revogação. É uma **dissuasão client-side**: nenhuma
proteção local é inquebrável. O proprietário tem uma licença **dev** (não
distribuir) que ignora o anti-RE para manutenção. Para liberar uma máquina
bloqueada por falso positivo, apague o `tamper.flag`.

> Em repositório público, artifacts de licença podem ser acessíveis a quem tem
> leitura no repositório. Para privacidade total, emita localmente ou use um
> repositório privado para o workflow.

---

## O que a análise do original mostrou

O alvo foi `tinytask-1-77.exe` (PE32 GUI, ~36 KB, 4 seções, sem assinatura
digital) e o `tinytask-1-77.ini`. A análise estática de imports e strings
mostrou:

- gravação/reprodução de mouse e teclado com tempos, velocidade de 1–100,
  repetições e reprodução contínua;
- atalhos globais, incluindo os padrões `Ctrl+Shift+Alt+R` / `Ctrl+Shift+Alt+P`,
  e parada por `Pause`/`ScrollLock`;
- arquivos `.rec`, diálogos de abrir/salvar, `ShellExecute` para o site,
  `GetPrivateProfile*` para o INI e `comdlg32` para os diálogos;
- toolbar desenhada com GDI (`BitBlt`, `GetPixel`, `CreateBitmap`) e suporte a
  imagem BMP personalizada;
- "compilação" para um `.exe` autônomo com velocidade e repetições;
- imports `GetAsyncKeyState`/`GetCursorPos`/`SetTimer`/`keybd_event` e ausência
  de `SetWindowsHookEx`, indicando captura por temporizador (polling).

O Taldo Macro usa **hooks globais de baixo nível** (`WH_KEYBOARD_LL`/
`WH_MOUSE_LL`) para gravar e **`SendInput`** para reproduzir — mais preciso que
o polling do original — e mantém o mesmo conceito de barra compacta, atalhos,
velocidade, repetições, arquivos e parada de emergência.

---

## Estrutura do projeto

```
TaldoMacro/
  TaldoMacro.exe        aplicativo final
  TaldoMacro.ini        configurações (criado ao abrir)
  build.ps1              compila com o csc do .NET Framework 4.8
  make_icon.ps1          gera src/app.ico
  release.ps1            publica uma versão (commit + tag + push)
  README.md              este manual
  README-GITHUB.md       passo a passo de GitHub, Actions, atualizações e licenças
  GUIA-LICENCAS.md       guia completo de emissão, revogação e gestão
  Gerar-Licenca.cmd      atalho de dois cliques para emitir licença
  Listar-Licencas.cmd    atalho para listar as licenças emitidas
  .github/workflows/     release, issue license e revoke license
  licenses/
    revoked.json         lista pública de licenças revogadas
  tools/
    sign-license.ps1     assina uma licença
    manage-licenses.ps1  emite, lista, valida, revoga e desfaz revogação
    gerar-licenca.ps1    wizard usado pelo Gerar-Licenca.cmd
  src/
    Native.cs            hooks globais e SendInput
    Model.cs             gravação, payload do EXE e INI
    ImageMatch.cs        busca de imagem (NCC + amostragem)
    Dialogs.cs           diálogos numéricos e de imagem
    UpdateChecker.cs     consulta a última Release no GitHub
    UpdateDialog.cs      diálogo de atualização e prompt de repositório
    LicenseManager.cs    validação RSA, expiração e revogação
    Protection.cs        detecção de depurador/ferramentas de análise
    LicenseForm.cs       ativação de licença
    OskHelper.cs         clique no Teclado Virtual vira tecla
    MainForm.cs          barra, gravação, reprodução e menus
    Program.cs           entrada e autoteste
    AssemblyInfo.cs      versão/descrição do EXE
    app.manifest         DPI aware
    app.ico              ícone
```

Para recompilar:

```powershell
.\build.cmd
```

Opcional (autoteste do buscador de imagem, sem interface):

```powershell
.\TaldoMacro.exe --selftest
# grava o resultado em selftest.txt
```

---

## Diagnóstico

Se a captura ou a reprodução não se comportar como esperado, você pode gerar um
log com as posições, scores da busca de imagem e decisões de fallback:

```powershell
$env:MT_DEBUG_LOG="1"
.\TaldoMacro.exe
```

O arquivo `TaldoMacro_debug.log` (ao lado do EXE) registra cada F9, cada clique,
as buscas de imagem (posição e score) e o que foi feito quando a imagem não foi
encontrada. Feche o app e apague o log quando terminar.

---

## Limitações e cuidados

- A imagem precisa estar **visível na tela** (janela não minimizada nem
  coberta). Se a janela mudar de escala/rotação, a busca pode falhar.
- Para controlar aplicativos executados **como administrador**, o Taldo Macro
  também precisa ser executado como administrador.
- Jogos com anti-cheat podem bloquear entrada simulada; use por sua conta e
  risco e respeite os termos do jogo.
- A reprodução envia os mesmos códigos físicos de tecla; mantenha o mesmo layout
  de teclado usado na gravação.
- Gravações podem conter teclas digitadas (senhas inclusive) e trechos da tela.
  Salve e compartilhe com cuidado.
- O clique por imagem do F9 usa o botão esquerdo.
- Iniciar uma nova gravação substitui a gravação em memória; salve antes se
  precisar dela.

---

Feito a partir da engenharia reversa do TinyTask 1.77 (© 2019, tinytask.net),
com código e melhorias próprios.
