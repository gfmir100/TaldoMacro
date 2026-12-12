# Gerenciando licenças do Taldo Macro

Este guia explica o ciclo completo: emitir, entregar, renovar, listar, revogar
e desfazer revogação. O app **Taldo Macro 2.0.1** exige uma licença assinada
digitalmente.

---

## 1. Como a licença funciona

- Cada licença é um **token assinado** (RSA-2048/SHA-256) com:
  - **ID** único (GUID);
  - **nome** do cliente;
  - data de emissão e **expiração** (30 dias por padrão);
  - indicador **dev** (licença do proprietário, ignora o anti-RE).
- O app tem a **chave pública** embutida e valida a assinatura offline.
- A **chave privada** fica só com você (fora do repositório).
- A licença é salva no computador do cliente em
  `%APPDATA%\TaldoMacro\license.key`.
- A revogação é uma lista pública de IDs em
  `licenses/revoked.json` no repositório. O app consulta essa lista ao abrir
  (online) e guarda um cache para uso offline.
- O token não pode ser editado: qualquer alteração invalida a assinatura.

---

## 2. Onde fica cada coisa

| Item | Caminho |
|---|---|
| Pasta do app | `C:\Users\Administrator\Documents\Projeto Padrão\TaldoMacro` |
| Executável | `...\TaldoMacro\TaldoMacro.exe` |
| Chave privada | `C:\Users\Administrator\Documents\TaldoMacro-keys\license-private.xml` |
| Chave pública | `C:\Users\Administrator\Documents\TaldoMacro-keys\license-public.xml` |
| Controle local de licenças | `C:\Users\Administrator\Documents\TaldoMacro-licenses\issued.json` |
| Arquivos `.key` emitidos | `C:\Users\Administrator\Documents\TaldoMacro-licenses\keys` |
| Lista de revogação | `...\TaldoMacro\licenses\revoked.json` |
| Licença no PC do cliente | `%APPDATA%\TaldoMacro\license.key` |
| Sua licença dev | `%APPDATA%\TaldoMacro\license.key` (não distribuir) |
| Secret do GitHub | `LICENSE_PRIVATE_KEY` em Settings → Secrets → Actions |
| Repositório | https://github.com/gfmir100/TaldoMacro |
| Releases | https://github.com/gfmir100/TaldoMacro/releases |
| Actions | https://github.com/gfmir100/TaldoMacro/actions |

**Backup obrigatório:** copie `license-private.xml` e a pasta
`TaldoMacro-licenses` para um local seguro. Sem a chave privada você não
consegue emitir novas licenças com a chave pública atual.

---

## 3. Emitir uma licença

### Jeito mais fácil — dois cliques (para leigo)

1. Abra a pasta **Taldo Macro**.
2. Dê **dois cliques** em **`Gerar-Licenca.cmd`**.
3. Digite o **nome do cliente** e pressione **Enter**.
4. Digite os **dias** (ex.: `30`) e pressione **Enter**. Se só der Enter, usa 30.
5. O **código da licença** é copiado para a área de transferência.
6. O arquivo `.key` fica salvo em
   `C:\Users\Administrator\Documents\TaldoMacro-licenses\keys` como backup.
7. **Cole o código** na conversa/e-mail para o cliente.

É isso. O cliente cola o código no Taldo Macro e clica em **Ativar licença**.
O arquivo `.key` não precisa ser enviado; ele contém exatamente o mesmo texto.

> O código tem cerca de 600 caracteres porque carrega a assinatura RSA e
> funciona offline. Para um código curto de 12 caracteres, o app precisaria
> buscar a licença online; não é o padrão.

Para ver as licenças já emitidas, dê dois cliques em **`Listar-Licencas.cmd`**.

### Opção A — pelo gerenciador local (recomendado)

```powershell
cd "C:\Users\Administrator\Documents\Projeto Padrão\TaldoMacro"
.\manage-licenses.cmd new -Name "Cliente" -Days 30
```

O comando:

- gera um ID único;
- cria `TaldoMacro_Cliente_<id>.key` em `Documents\TaldoMacro-licenses\keys`;
- registra no controle local (`issued.json`);
- mostra nome, ID, validade e caminho do arquivo.

Envie o arquivo `.key` ao cliente. Ele deve **abrir o arquivo, copiar todo o
conteúdo** e colar no app.

Variações:

```powershell
# 7 dias
.\manage-licenses.cmd new -Name "Cliente" -Days 7

# licença dev do proprietário (NÃO enviar para clientes)
.\manage-licenses.cmd new -Name "gfmir100" -Days 36500 -Dev

# ID fixo (opcional)
.\manage-licenses.cmd new -Name "Cliente" -Days 30 -Id "00000000-0000-0000-0000-000000000000"
```

### Opção B — pelo GitHub Actions

1. Abra **Actions → Issue license → Run workflow**.
2. Informe:
   - **Nome do cliente**;
   - **Dias** (30 por padrão);
   - **ID** (deixe vazio para gerar);
   - **dev** = `false` para clientes.
3. Espere o run terminar (checkout + assinatura, ~40 s).
4. Baixe o artifact **`taldomacro-license`**.
5. Envie o `license.key` ao cliente.

Depois, importe para o controle local:

```powershell
.\manage-licenses.cmd import -File "C:\caminho\license.key"
```

> Em repositório público, o artifact pode ser acessível a quem tem leitura no
> repositório. Para privacidade total, use a emissão local.

### Opção C — script de assinatura direto

```powershell
.\tools\sign-license.ps1 -Name "Cliente" -Days 30 -OutFile "cliente.key"
```

O gerenciador local faz o mesmo e ainda registra no controle.

---

## 4. Entregar e ativar no cliente

1. Envie o **código** por um canal privado (WhatsApp, e-mail, Drive). Se preferir,
   envie o arquivo `.key` — é o mesmo conteúdo.
2. O cliente abre o Taldo Macro.
3. Na primeira execução, aparece **Taldo Macro — Licença**.
4. Ele cola o código no campo e clica **Ativar licença**.
5. Se o app já estiver ativo: clique com o botão direito na barra →
   **Licença...** → cole a nova licença → **Ativar licença**.
6. A licença fica salva em `%APPDATA%\TaldoMacro\license.key`.
7. O app mostra o nome, o ID e a validade em **Licença...** e em **Sobre**.

**Renovação:** emita uma nova licença antes de expirar e envie. O cliente
substitui a antiga pelo mesmo caminho. A licença antiga continua válida até a
data dela (a menos que seja revogada).

---

## 5. Listar e consultar

**Jeito mais fácil:** dê dois cliques em **`Listar-Licencas.cmd`**.

Ou pelo terminal:

```powershell
.\manage-licenses.cmd list
```

Mostra:

- nome;
- ID curto;
- data de expiração;
- dias restantes;
- status: **ATIVA**, **EXPIRADA** ou **REVOGADA**;
- caminho do arquivo `.key`.

A lista de revogação é consultada no GitHub. Use `-NoOnline` para olhar apenas o
arquivo local (útil sem internet):

```powershell
.\manage-licenses.cmd list -NoOnline
```

Para validar um arquivo específico:

```powershell
.\manage-licenses.cmd validate -File "caminho\license.key"
```

> Licenças emitidas pelo GitHub Actions só aparecem no `list` depois de
> `import`.

---

## 6. Revogar (bloquear) uma licença

Pegue o **ID** da licença:

- no `list`;
- no app do cliente (**Licença...** ou **Sobre**);
- na mensagem de violação anti-RE;
- no resumo do workflow de emissão.

### Forma recomendada — GitHub Actions

1. **Actions → Revoke license → Run workflow**.
2. Informe o **ID**.
3. Espere o run; ele adiciona o ID em `licenses/revoked.json` e faz commit.
4. O app do cliente, **na próxima abertura e com internet**, busca a lista,
   mostra **“Licença revogada pelo fornecedor.”** e não abre.

### Forma local

```powershell
.\manage-licenses.cmd revoke -Id "<id>"
# ou
.\manage-licenses.cmd revoke -File "cliente.key"
```

Isso atualiza o `licenses/revoked.json` local. Depois **publique** de uma das
formas:

- commit/push pelo GitHub Desktop; ou
- prefira o workflow acima (mais simples).

Escolha **um** caminho para não conflitar o arquivo local com o do GitHub.

### Forma manual

Edite `licenses/revoked.json`:

```json
{
  "updated": "2026-12-11T00:00:00Z",
  "revoked": [
    "ID-DA-LICENCA"
  ]
}
```

Commit/push. O app aplica na próxima abertura online.

---

## 7. Desfazer uma revogação

```powershell
.\manage-licenses.cmd unrevoke -Id "<id>"
```

Depois commit/push do `licenses/revoked.json`.

Também é possível remover o ID manualmente do JSON e publicar.

O app atualiza o cache na próxima abertura **com internet**. Se o cliente estiver
offline, o cache antigo continua valendo até ele conectar.

---

## 8. Remover do controle local (não é revogar)

```powershell
.\manage-licenses.cmd remove -Id "<id>"
```

Isso remove apenas o registro do seu controle local (`issued.json`). O arquivo
`.key` permanece na pasta. **Não** bloqueia uma licença já entregue. Para
bloquear, use `revoke`.

Para apagar o arquivo emitido, exclua o `.key` da pasta
`Documents\TaldoMacro-licenses\keys`.

---

## 9. Anti-engenharia-reversa

O app detecta depurador e ferramentas como dnSpy, ILSpy, IDA, Ghidra, x64dbg,
WinDbg, Cheat Engine, Scylla, HxD etc.

Ao detectar:

- grava `%APPDATA%\TaldoMacro\tamper.flag`;
- mostra o **ID da licença** e o motivo;
- não abre o app.

Ações:

1. Anote o ID mostrado.
2. Revogue o ID pelo **Revoke license** (durable, no GitHub).
3. O bloqueio local também impede a abertura naquela máquina.

Se for **falso positivo** (por exemplo, você abriu uma ferramenta de análise na
sua própria máquina), apague `%APPDATA%\TaldoMacro\tamper.flag`.

A licença **dev** do proprietário ignora o anti-RE. Não distribua essa licença.

> Proteção client-side é dissuasão, não garantia absoluta. A revogação no GitHub
> é a parte durável; o app precisa abrir online para buscá-la.

---

## 10. Sua licença dev

A máquina do proprietário já tem uma licença **dev** em
`%APPDATA%\TaldoMacro\license.key`, com validade longa e anti-RE desativado.
Ela serve para desenvolver/testar. **Não envie** essa licença para clientes e
não a coloque no repositório.

---

## 11. Segurança e backups

- **Nunca** commite `license-private.xml` nem o `issued.json`.
- Faça backup da chave privada e do controle local.
- Se perder a chave privada, não consegue emitir novas licenças para a chave
  pública atual; as licenças já emitidas continuam validando.
- O secret `LICENSE_PRIVATE_KEY` já está configurado no repositório. Se recriar o
  repositório, cadastre de novo.
- O `licenses/revoked.json` é público (contém apenas IDs).
- O token da licença contém nome/ID/validade; envie em canal privado.
- Em repositório público, baixe os artifacts de licença e apague/limite o acesso
  se for necessário.

---

## 12. Problemas comuns

| Problema | Causa/ação |
|---|---|
| “Licença inválida” | Token incompleto, produto errado ou chave pública diferente. Copie o `.key` inteiro. |
| “Licença expirada” | Emita uma nova licença e envie. |
| “Licença revogada” | ID está em `revoked.json`; faça `unrevoke` ou emita outra. |
| “Nenhuma licença ativada” | O cliente ainda não colou/ativou. |
| App bloqueia mesmo após unrevoke | Conecte à internet e abra de novo; o cache atualiza. |
| Workflow de emissão falha | Secret `LICENSE_PRIVATE_KEY` ausente/errado. |
| Artifact não aparece | Aguarde o run terminar; use o run correto. |
| IA do ícone não gerou | O provedor de imagem exige saldo; use `make_icon.ps1 -SourceImage`. |

---

## 13. Referência rápida

```powershell
cd "C:\Users\Administrator\Documents\Projeto Padrão\TaldoMacro"

# emitir 30 dias
.\manage-licenses.cmd new -Name "Cliente" -Days 30

# listar
.\manage-licenses.cmd list

# validar
.\manage-licenses.cmd validate -File "caminho\license.key"

# importar do GitHub
.\manage-licenses.cmd import -File "caminho\license.key"

# revogar
.\manage-licenses.cmd revoke -Id "<id>"

# desfazer revogação
.\manage-licenses.cmd unrevoke -Id "<id>"

# remover do controle local
.\manage-licenses.cmd remove -Id "<id>"
```

No GitHub:

- **Issue license** → emitir;
- **Revoke license** → revogar;
- **Releases** → versões do app.

No app do cliente:

- **Licença...** → colar a licença → **Ativar licença**.
