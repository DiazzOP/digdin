# Distribuir — documento técnico completo

Estado do código na versão **0.8.17** (30/11/2026). Escrito para revisão externa (análise de arquitetura, regras e
pontos fracos) e para preparar o terreno de uma automação futura. Descreve **o que o código faz hoje**, com o arquivo
e o símbolo de cada parte. Nomes de contas aqui são fictícios (`FonteAlfa`, `fonte_beta`, `altconta72`…), como nos
testes.

Leitura complementar: `docs/LIMITEDS.md` (visão de uso), `docs/SALDO-E-COTA.md` (cota de 30 dias e saldo, que alimentam
o espaço), `docs/LIMITEDS-VENDA.md` (aba Limiteds, que compartilha inventário e mercado).

---

## 1. Objetivo do módulo

Contas **origem** recebem Limiteds (saques da AstraFlip). O Distribuir planeja **trades** que levam esses Limiteds para
contas **destinatárias**, que depois os vendem no Marketplace. O Robux da venda cai na destinatária, e por isso cada
destinatária só pode receber Limiteds até o limite do que ela consegue movimentar: a **cota de transferência de 30
dias** do Roblox Plus, opcionalmente limitada por uma **meta líquida** por conta.

Cada trade leva **até 3 Limiteds** da origem. A destinatária precisa oferecer algo na trade (o Roblox não aceita trade
de um lado só), e por isso manda um **Small**: um Limited barato (RAP ≤ limite configurado) usado só como item de apoio.
A origem pode mandar um Small de volta para repor.

O app **planeja, abre a página, pré-seleciona os itens e confere**. Quem envia e quem aceita a trade é sempre a pessoa,
no site do Roblox.

---

## 2. Regras invioláveis do projeto (estado atual)

Estas regras são decisões do dono do projeto e estão refletidas no código. Uma automação futura precisa decidir
explicitamente sobre cada uma; nenhuma deve ser quebrada por acidente.

| Regra | Onde é garantida |
|---|---|
| O app **nunca envia, aceita, contrapropõe nem recusa** uma trade | `TradeAssist.js`: regex `NEVER` checada em todo controle clicado; o script só clica cartões de item, abas de inventário e setas de página |
| O app **nunca compra com Robux** | Nenhum endpoint de compra é chamado em todo o projeto |
| Nada de **cookies, tickets ou tokens em logs** | `Logging.JsonShape` registra só nomes e tipos de campos; `SaveTradePageOutline` grava a estrutura da página sem valores nem nomes |
| **Isolamento de sessões**: cada conta tem perfil WebView2 próprio; o cookie fica no cofre criptografado (DPAPI) | `SessionTab`, `VaultFile`; o cookie só vai para `https://*.roblox.com` |
| Pedidos à **Rolimons nunca levam cookie** | `RolimonsApi` |
| **Captcha e 2FA nunca são contornados**: a pessoa resolve no site | Fluxo inteiro: o app só observa a resposta do envio/aceite |
| A aba Limiteds nunca anuncia, muda preço ou retira item | `MainForm.Selling.cs` só abre a página do item |

Observação para quem for propor automação: automatizar envio/aceite de trades provavelmente conflita com os Termos de
Uso do Roblox, além das regras acima. Por isso a seção 12 trata a automação como **orquestração em volta dos portões
humanos**, não como remoção deles.

---

## 3. Mapa de arquivos

| Camada | Arquivo | Linhas | Papel |
|---|---|---:|---|
| Core | `src/RbxSwitcher.Core/Limiteds/Plan.cs` | 117 | Modelo: `StepState`, `CopyRef`, `PlanStep`, `Exclusion`, `DismissedCopy`, `DistributionPlan` |
| Core | `src/RbxSwitcher.Core/Limiteds/Planner.cs` | 362 | Papéis, espaço, liquidez, **`Build`** (planejador), `ReadyCheck`, `Revalidate`, textos do porquê |
| Core | `src/RbxSwitcher.Core/Limiteds/Valuation.cs` | 104 | Preço, líquido, classificação Small, **`Space`** (espaço da conta) |
| Core | `src/RbxSwitcher.Core/Limiteds/PlanInventory.cs` | 90 | Inventário "como o plano vê": compensa o atraso da Rolimons e o holding |
| Core | `src/RbxSwitcher.Core/Limiteds/Trades.cs` | 313 | Parsers de trade (v1/v2), **`TradeVerifier`**, **`PlanUpdates`** (aplicar trade ao plano) |
| Core | `src/RbxSwitcher.Core/Limiteds/TradeAssistPlan.cs` | — | O que a página deve selecionar; **`TradeSignals`** (detectar envio/aceite pela rede da aba) |
| Core | `src/RbxSwitcher.Core/Limiteds/Holds.cs` | 128 | Quando cada cópia sai do holding (2 dias trade / 7 dias compra) |
| Core | `src/RbxSwitcher.Core/Limiteds/LimitedModels.cs` | 77 | `LimitedCopy`, `AccountInventory`, `ItemMarket`, **`DistributionSettings`** |
| Core | `src/RbxSwitcher.Core/Limiteds/InventoryRefresher.cs` | — | Leitura do inventário (Roblox + Rolimons), `MarkSeen` |
| Core | `src/RbxSwitcher.Core/Finance/QuotaCalculator.cs` | — | Cota de 30 dias e liberações futuras (entra no espaço) |
| App | `src/RbxSwitcher.App/MainForm.Distribute.cs` | 771 | Orquestração: gerar, ler, abrir trade, sinais de envio/aceite, conferir, localizar |
| App | `src/RbxSwitcher.App/Browser/TradeAssist.js` | 448 | Script injetado na página de trade (pré-seleção e abrir trade recebida) |
| App | `src/RbxSwitcher.App/Browser/TradeAssist.cs` | 53 | Injeta o script e lê o resultado (`window.__rbxswAssist`) |
| App | `src/RbxSwitcher.App/Browser/SessionTab.cs` | — | Aba WebView2 por conta; intercepta respostas de `trades.roblox.com` |
| App | `src/RbxSwitcher.App/UI/DistributeView.cs` | 384 | Tela: Sugestões, Em andamento, Ficaram de fora, Histórico, Vendas |
| App | `src/RbxSwitcher.App/UI/DistributionDialog.cs` | 202 | "Configurar…": origens, destinatárias, parâmetros |
| Testes | `tests/RbxSwitcher.Core.Tests/PlanTests.cs` (planner + trades), `DistributeReviewTests.cs`, `ReviewFixTests.cs`, `HoldTests.cs`, `SellingTests.cs` | — | 325 testes no total da suíte; dados fictícios |

---

## 4. Modelo de dados

### 4.1 Cópia e inventário

```csharp
record LimitedCopy(long UserAssetId, long AssetId, string Name, int? Serial, long? Rap, bool? OnHold,
                   bool FromRolimons = false, DateTimeOffset? SeenUtc = null);
```

- `UserAssetId` identifica a **cópia física** (a mesma cópia nunca conta duas vezes). Sem ele, a cópia é "a conferir".
- `OnHold`: o Roblox segura itens recebidos (2 dias após trade, 7 após compra na loja). `null` = o Roblox não disse;
  aí vale `AccountInventory.HoldsFromRolimons`.
- `FromRolimons`: a lista de colecionáveis do Roblox **omite** UGC Limiteds novos e cópias em holding; a Rolimons lista
  essas, com atraso de horas.
- `SeenUtc`: quando o app viu a cópia pela primeira vez (base para estimar o holding).

`AccountInventory`: `Copies`, `Complete` (todas as páginas lidas), `ReadUtc`, `Problem`, `RolimonsProblem`,
`AdjustedUtc` (uma trade conferida moveu cópias antes da próxima leitura real).

### 4.2 Configuração (`DistributionSettings`, no cofre)

| Campo | Padrão | Uso no Distribuir |
|---|---|---|
| `FeePercent` | 30 | Líquido = preço × (100 − taxa) / 100, arredondado para baixo |
| `DefaultTargetNet` / `TargetNetByAccount` | 0 (sem teto) | Meta líquida: teto de Robux parados por destinatária |
| `SmallRapLimit` | 1.000 | Cópia com **todos** os sinais de preço ≤ limite é Small |
| `MinSmallsReserve` | 1 | Smalls **liberados** que cada origem guarda (saques da AstraFlip) |
| `DaysToSale` | 7 | Dias do envio até o Robux da venda cair |
| `UseSpaceAtSale` | true | Planejar pelo espaço "na venda" (cota que a janela de 30 dias terá liberado) |
| `PreferRolimonsValue` | false | Usar valor Rolimons em vez do RAP |
| `SourceAccounts` | — | Origens |
| `DestinationGroup` / `DestinationAccounts` | — | Destinatárias: escolhidas uma a uma; vazio = todas do grupo |
| `PreselectTradeItems` | true | "Abrir trade" pré-seleciona os itens |
| `OpenDestinationAfterSend` | true | Depois do envio conferido, abre a destinatária na trade para aceitar |
| `ManualPrice` | — | Preço manual por item (vence RAP e Rolimons) |

Constante de código (não configurável): `Planner.DestinationSmallsKept = 1` — Smalls que cada destinatária mantém depois
de cada trade.

### 4.3 Plano

```csharp
class PlanStep {
  const int MaxLimiteds = 3;
  string Id;                         // "E001", "E002"… (DistributionPlan.NextNumber)
  long SourceId, DestinationId; string SourceName, DestinationName;
  List<CopyRef> Limiteds;            // 1..3
  CopyRef? SourceSmall;              // opcional
  CopyRef? DestinationSmall;         // sempre há um em etapa nova
  bool WaitsForSmall;                // o Small da destinatária está em holding (ou chega com outra etapa)
  bool WaitsForRelease;              // um Limited da etapa ainda está em holding na origem
  StepState State;
  DateTimeOffset CreatedUtc; DateTimeOffset? OpenedUtc, CompletedUtc;
  long? TradeId;
  List<string> Why;                  // explicação em português de cada escolha
  string? Attention;                 // o que precisa de olho humano
  List<PlanEvent> History;           // eventos datados (dedupe do mesmo texto seguido)
  List<CopyRef>? ActualFromSource, ActualFromDestination; // o que de fato foi na trade
  long Net => Limiteds.Sum(c => c.Net ?? 0);
}

class DistributionPlan {
  List<PlanStep> Steps; List<Exclusion> Exclusions; DateTimeOffset? BuiltUtc;
  int NextNumber; List<DismissedCopy> Dismissed;
}
```

`CopyRef(UserAssetId, AssetId, Name, Serial, Net?, OnHold)` é a cópia como o plano a guarda.
`Exclusion(Copy, SourceId, SourceName, Why, Dismissed)` é uma cópia da origem que ficou fora, com o motivo.
`DismissedCopy(UserAssetId, AtUtc, DestinationId?, DestinationName?)`: descarte de sugestão, por destinatária.

Tudo (plano, configurações, inventários, finanças) vive no **cofre criptografado** (`VaultFile`), salvo com
`RequestSave()`.

---

## 5. Máquina de estados da etapa

```
                 Build (sugere)
                      │
                      ▼
   ┌──────────── Suggested ─────────────┐
   │  "Descartar" → removida + Dismiss   │  recalculada livremente a cada Build
   │                                     │
   │ "Abrir trade" (ReadyCheck ok)       │
   ▼                                     │
 Opened ──(envio detectado e confere)──► Sent ──(aceite + confere, Completed no Roblox)──► Completed
   │  │                                  │  │
   │  └─(Revalidate: composição mudou     │  └─(Declined/Expired/Countered/Inactive)──► Declined
   │     ou cópias já no destino)──┐      │
   │                               ▼      ▼
   └──────────(trade não bate)──► NeedsCheck ──(conferência manual: Informar ID / Localizar)──► Sent/Completed/Declined
                                                     │
   Opened/Sent/NeedsCheck ──"Descartar"──► Discarded (fica no histórico)
```

| Estado | Prende cópias? (`Reserved`) | Conta como entrada comprometida no espaço? (`Committed`) | Recalculado pelo `Build`? |
|---|---|---|---|
| `Suggested` | não | não | sim (apagado e refeito) |
| `Opened` | sim | sim | não |
| `Sent` | sim | sim | não |
| `NeedsCheck` | sim | sim | não |
| `Completed` | não | não (as cópias já estão no inventário) | não |
| `Declined` | não | não | não |
| `Discarded` | não | não | não (some se nunca foi aberta) |

---

## 6. O planejador (`Planner.Build`)

Função **pura**: `Build(PlanInput input, DistributionPlan current) → DistributionPlan`.
`PlanInput(Accounts: AccountSnapshot[], Settings, Market, Now)`; `AccountSnapshot(UserId, Username, Group, SessionOk,
Finance, Inventory)`. O app monta os snapshots com `PlanInventory.For(...)` aplicado (seção 7).

### 6.1 Passo a passo

1. **Herança do plano atual**
   - mantém todas as etapas que não são `Suggested`, exceto `Discarded` que nunca foi aberta;
   - mantém `Dismissed` só para cópias que ainda estão em alguma origem (inventário incompleto = mantém);
   - guarda as sugestões antigas (`oldSuggested`) para reaproveitar o **Id** de uma sugestão com a mesma composição
     (mesma origem, destinatária e conjunto de Limiteds).
2. **Reservadas**: cópias de etapas `Opened/Sent/NeedsCheck` (`Reserved`) não entram em nada.
3. **Destinatárias** (`RoleOf == Destination`), para cada uma:
   - bloqueada se a sessão expirou, ou se `Space(...)` voltou `null` (motivos em `SpaceView.Blocks`);
   - `Remaining = Before = Space(…, committed: Committed(plan, id))`;
   - `Smalls` = Smalls não reservados, **liberados primeiro**, depois do RAP menor para o maior.
4. **Origens** (`RoleOf == Source`):
   - `sourceSmalls` = Smalls **liberados** não reservados, do RAP menor para o maior; `sourceSmallTotal` = quantos;
   - origem bloqueada se: sessão expirada, inventário incompleto, ou sem Plus ativo/trial confirmado;
   - cada cópia **não-Small** e não reservada vira candidata, exceto: origem bloqueada (exclusão) ou sem preço
     (exclusão "sem preço estimado").
5. **Ordem das candidatas**:
   `OrderBy(OnHold) → ThenByDescending(Liquidity.Score) → ThenByDescending(Net) → ThenBy(UserAssetId)`.
   - `Liquidity.Score` = vendas/dia limitado a 1 (≥ 1/dia empata), ou demanda Rolimons (4→1, 3→0,7, 2→0,4, 1→0,2,
     outro→0,05), ou 0.
6. **Para cada candidata** (guloso, uma passada):
   1. `fits` = destinatárias não bloqueadas com `Remaining ≥ net` e sem descarte daquela cópia para elas.
      - nenhuma e a cópia foi descartada → exclusão `Dismissed` ("sugestão descartada por você para @x em …");
      - nenhuma → exclusão "sem espaço para N líquidos: o maior espaço livre é M em @y" (ou "nenhuma destinatária
        liberada: …").
   2. **Encaixe**: se já existe etapa nova desta passada com a mesma origem, < 3 Limiteds, mesmo `WaitsForRelease`
      (cópia em holding só entra em etapa que também espera) e a destinatária dela está em `fits` → entra nela (a de
      maior `Remaining`). `Remaining -= net`.
   3. **Etapa nova**:
      - `withSmall` = `fits` com pelo menos 1 Small, ordenadas por `Remaining` desc, depois teto diário desc;
        nenhuma → exclusão "as destinatárias com espaço não têm Small para enviar na troca";
      - `spare` = `sourceSmallTotal − usados > MinSmallsReserve`;
      - `keeping` = `withSmall` onde a destinatária tem **mais de 1 Small** **ou** a origem tem Small de sobra;
        nenhuma → exclusão "têm só 1 Small e ficariam sem nenhum… @origem não tem Small liberado além da reserva";
      - escolhe `keeping[0]`; o Small da destinatária é o primeiro da lista dela (removido da lista);
      - `WaitsForSmall = destSmall.OnHold`; `WaitsForRelease = cópia.OnHold`;
      - se a destinatária **precisava** (tinha só 1 Small), a origem manda um Small **agora** (`GiveSourceSmall`), que
        entra na lista da destinatária como em holding e em `Incoming` (outra etapa pode usá-lo, esperando);
      - `Remaining -= net`.
7. **Reposição** (segunda passada): etapas novas sem Small da origem recebem um, na ordem do plano, enquanto a origem
   tiver Small além da reserva.
8. **Fechamento**: cada etapa ganha o texto "Espaço de @x: antes → depois"; Id reaproveitado ou `NewId()`; log
   "sugerida".

### 6.2 Propriedades que o algoritmo garante (e as que não garante)

Garante:
- nenhuma cópia em duas etapas; nenhuma cópia reservada replanejada;
- soma das etapas por destinatária ≤ espaço calculado;
- toda etapa nova tem Small da destinatária; a destinatária termina cada etapa com ≥ 1 Small;
- a origem nunca fica abaixo da reserva de Smalls liberados;
- cópias em holding não atrasam etapas que podem sair agora;
- toda cópia não colocada aparece em `Exclusions` com um motivo.

Não garante:
- **ótimo global**: é guloso de uma passada (por liquidez e líquido, destinatária de maior espaço). Não resolve
  bin-packing de espaço nem minimiza o número de trades;
- equilíbrio entre destinatárias além do "maior espaço primeiro";
- uso ótimo dos Smalls (a prioridade para quem ficaria zerada é local, por ordem de chegada das candidatas).

### 6.3 Espaço de uma conta (`Valuation.Space`)

```
ocupado      = saldo + pendentes + líquido do estoque (não-Smalls) + entradas comprometidas
teto agora   = min(meta, cota de 30 dias restante)                     (meta 0 = só a cota)
teto venda   = min(meta, cota restante + liberações da janela até DaysToSale)
espaço       = max(0, teto − ocupado)      (agora ou "na venda", conforme UseSpaceAtSale)
```

Bloqueios (`Blocks`, qualquer um → espaço `null`): sem Plus ativo confirmado; cota de 30 dias não lida ou esgotada;
saldo ou pendentes não lidos; inventário incompleto; cópia sem preço.

A cota vem de `QuotaCalculator` (`docs/SALDO-E-COTA.md`): tetos do Roblox e restrição da conta, histórico de saídas de
30 dias, janela móvel.

### 6.4 Preço e Small

- `PriceOf`: preço manual → valor Rolimons (se `PreferRolimonsValue`) → RAP conhecido (mercado, depois o da cópia) →
  sem preço.
- `IsSmall`: Small só se **todos** os sinais conhecidos (RAP de mercado, valor Rolimons, RAP da cópia) forem ≤
  `SmallRapLimit`; nenhum sinal conhecido → não é Small. (Evita que um RAP errado de item migrado esconda um Limited
  caro como Small.)

---

## 7. Inventário "como o plano vê" (`PlanInventory.For`)

Problema: a lista do Roblox omite cópias em holding e UGC novos; a Rolimons cobre, mas atrasa horas.
Compensações, sem tocar no inventário gravado:

1. **Saiu numa trade concluída** do plano e a Rolimons ainda lista → removida (por até `RolimonsLag` = 2 dias).
2. **Teto pelas cópias próprias do Marketplace**: quando a leitura das cópias da conta por item (feita pela aba
   Limiteds) é **posterior** ao inventário e a qualquer trade do item, ela limita quantas cópias "só Rolimons" são
   reais e diz se estão todas em holding.
3. **Chegou numa trade concluída** do plano e as leituras ainda não mostram → acrescentada como em holding, por
   `ArrivalGrace` = 2 dias + 6 h (o holding inteiro).

Cópias que o próprio Roblox lista nunca são removidas.

---

## 8. Leituras e sua ordem (`RefreshDistributionReadsAsync`)

Uma conta por vez (origens primeiro), com pausa global quando o Roblox responde 429 (`_robloxPauseUntil`, dobra até 10
min). Para cada conta:

1. `RefreshFinanceAsync` — saldo, pendentes, Plus, tetos, restrição, histórico de saídas.
2. `RefreshInventoryAsync` (se a última tentativa tem mais de 2 min) — colecionáveis do Roblox + Rolimons.
3. `ReadSalesAsync` — vendas (31 dias, ou desde a primeira entrega à conta).
4. `ReadArrivalsAsync` — compras e trades concluídas, para datar o holding.

Depois: `EnsureMarketAsync` (mercado: RAP, vendas/dia, Rolimons), `CheckSentTradesAsync` (reconfere etapas `Sent`) e
`ReplanAfterChange` (`Build` se já havia plano + `Revalidate`).

Endpoints usados (todos `GET`, sessão da própria conta, exceto Rolimons sem cookie):
- `trades.roblox.com/v1/trades/{id}` (v2 como reserva), `trades.roblox.com/v1/trades/{Outbound|Completed|Inactive|Inbound}`.
  Desde o fim de novembro o detalhe vem no formato v2: `{ tradeId, status, participantAOffer, participantBOffer }`, sem
  data e sem id de cópia (itens por `collectibleItemInstanceId`, `itemTarget.targetId` como texto). `TradeParsers.Detail`
  aceita `id` ou `tradeId` e normaliza o status (`TradeParsers.Status`); a data vem da linha da trade nas listas
  (`TradeParsers.WithListDate`: em "Localizar" pela candidata, e numa trade concluída lida pelo ID, pela lista Completed);
- `inventory.roblox.com/v1/users/{id}/assets/collectibles`;
- `economy.roblox.com/v1/assets/{id}/resale-data`;
- `apis.roblox.com/transaction-records/v1/users/{id}/transactions?transactionType=Sale|Purchase|CurrencyTransfer`;
- os de finanças listados em `docs/SALDO-E-COTA.md`.

Cookie renovado pelo Roblox numa resposta é trocado no cofre e na aba (`ReplaceSessionIf` + `ReplaceCookie`).

---

## 9. Fluxo de uma etapa ponta a ponta

### 9.1 Gerar / atualizar
- "Gerar sugestões" → `GeneratePlan(manual: true)` = `Build` + `Revalidate` + salvar.
- Qualquer leitura nova → `ReplanAfterChange` (refaz sugestões se já existia plano).
- `Revalidate` (após leituras): etapa `Suggested/Opened` cujas cópias saíram da origem → `NeedsCheck` ("já estão no
  destino: trade feita fora do app?" ou "saiu sem esta etapa"); etapa `Opened` cuja composição deixou de valer
  (`ReadyCheck` sem o aviso de leitura velha) → `NeedsCheck`.

### 9.2 "Abrir trade" (`OpenTradeAsync`)
1. Se `Suggested`, roda `ReadyCheck`:
   - sessões, Plus, inventários lidos há ≤ 30 min nas duas contas;
   - saldo da destinatária lido há ≤ 30 min;
   - cópias e Small da origem ainda lá e liberados; Small da destinatária lá e liberado (ou "ainda vai chegar");
   - espaço da destinatária ≥ líquido da etapa.
   Com problemas: relê as duas contas, refaz o plano e checa de novo; se ainda falhar, mostra os motivos e para.
2. Marca `Opened` (+ `OpenedUtc`, log).
3. Troca para a aba da origem e navega para `https://www.roblox.com/users/{destino}/trade`.
4. Se `PreselectTradeItems`: injeta `TradeAssist.js` com `TradeAssistPlan.For(step)` e espera até 270 s.
   O resultado diz o que **de fato** está nas colunas "Sua oferta"/"Seu pedido"; o que faltar é anunciado para a pessoa
   completar. Com falha, a estrutura da página (sem valores) vai para `trade-pagina.txt` na pasta de dados.

### 9.3 Script de pré-seleção (`TradeAssist.js`)
- Espera a página montar (itens com nome do plano ou ≥ 4 imagens).
- Agrupa o plano por lado + nome do item. Para cada cópia: `find` (página atual → setas de página reconhecidas pelo
  rótulo "Página N" → busca pela lupa do inventário), pula cartões já escolhidos (`.is-unavailable`) e em holding
  ("Em retenção"), clica o cartão, espera o item aparecer na coluna (até 5 s; repete com sequência de ponteiro).
- Até 3 rodadas de verificação; o relatório final reflete o que está nas colunas.
- Limites: prazo de 240 s; nunca segue link; nunca clica controle que case com `NEVER`.

### 9.4 Envio (pessoa) → sinal → conferência
- `SessionTab` observa respostas `POST https://trades.roblox.com/...`:
  - `.../send` com 2xx → `TradeSignal(Sent, id?, parceiro da URL da página)`;
  - `.../trades/{id}/accept` com 2xx → `TradeSignal(Accepted, id)`.
- `OnTradeSignalAsync`:
  - **Sent**: escolhe entre as etapas `Opened/NeedsCheck` da origem (com aquele parceiro) a que **confere** com a trade
    lida; aplica (`ApplyVerifiedTrade`). Se `Sent` e `OpenDestinationAfterSend`, troca para a destinatária, abre
    `/trades` e usa o script em modo `open` para abrir a trade recebida. **Não aceita.**
  - **Accepted**: anota a hora exata do aceite (`Arrivals.Accepted`, usado no relógio do holding); acha a etapa pelo
    `TradeId` (ou uma da destinatária ainda sem trade que confira); reconfere até 4 vezes (1,5 s, depois 4 s) até o
    Roblox mostrar `Completed`.

### 9.5 Conferência (`TradeVerifier.Verify`)
1. Trade não é entre as duas contas → `WrongAccounts` (não desliga a trade já ligada).
2. Limiteds da origem: por `UserAssetId`; sem id, por item + série única; depois "outra cópia do mesmo item que o
   Roblox nomeia" (o plano passa a seguir a cópia real); cópias sem id iguais em número ao plano são as planejadas;
   senão → problema ("não está na trade" ou "cópias iguais sem id — a conferir").
3. Sobras de cada lado: Small (planejado ou substituto **com id**) é aceito com nota; qualquer outra coisa → problema.
4. Robux na trade → problema.
→ `Matches` ou `NeedsCheck`, com `FromSource`, `FromDestination`, `Notes` e os Limiteds reais.

### 9.6 Aplicação (`PlanUpdates.ApplyTrade`)
- Fechada sem trade (Declined/Expired/Countered/RejectedDueToError/Inactive) → `Declined` (cópias livres).
- Não confere → `NeedsCheck` com `Attention`.
- Aberta → `Sent`.
- Concluída → `Completed` + `CompletedUtc`; Limiteds = os reais; **move as cópias** entre os inventários em memória
  (marcadas em holding, `SeenUtc = agora`) até a próxima leitura real. Em seguida `ReplanAfterChange`.

### 9.7 Recuperação automática e manual
- **Automática** (0.8.18, `AutoLocateAsync`): etapas `Opened`/`NeedsCheck` sem trade ligada, até 7 dias depois de abertas
  (`PlanUpdates.NeedsLocating`), são procuradas sozinhas — depois de um envio sem número (3 tentativas), de uma leitura
  da trade que falhou, de um aceite não ligado, depois de cada replanejamento e em segundo plano (no máximo a cada 10 min
  por etapa). Liga só uma trade que confere (`FirstMatching`). Trade confirmada depois: `CompletedUtc` = criação da trade
  (`PlanUpdates.CompletedAt`), e as cópias não são movidas se a trade é mais antiga que o holding.
- O sinal de envio/aceite não se perde quando o corpo da resposta não pode ser lido; cada chamada de trade vai para o
  `app.log` sem valores (`[trades] POST trades.roblox.com/v<n>/trades/<n>/accept → 200 · sinal Accepted com id`), e
  chamadas de trade não reconhecidas também (`[trades] não reconhecida: …`).
- **Localizar trade no Roblox** (`LocateTradeCoreAsync`): lista Outbound/Completed/Inactive/Inbound da origem;
  `Candidates` = trades com a destinatária, criadas a partir de 1 h antes da etapa, **não ligadas a outra etapa**, mais
  novas primeiro (até 6); lê cada uma e aplica a primeira que confere (ou a mais nova que dá `NeedsCheck`, para mostrar
  a diferença).
- **Informar ID…**: aceita o endereço inteiro; avisa se a trade já está ligada a outra etapa.
- **Conferir agora**: relê a trade ligada.
- **0.8.20:** em v2, item listado como `itemType: "Bundle"` (cabeça dinâmica) vem com o id do pacote em `targetId`, não
  com o asset do inventário. `TradeVerifier.Find` casa então pelo nome + série (ou, sem série, pelo único item não-asset
  com esse nome); `TradeItem.ItemType` guarda o tipo.
- **0.8.19:** até então toda leitura de detalhe falhava com "trade: id ausente" (o Roblox passou a mandar `tradeId`), e
  nenhuma trade era confirmada: "Achei trades com essa conta, mas nenhuma pôde ser lida ou conferida". Em "Localizar",
  a trade já lida é aplicada direto (com a data da lista), sem ler de novo.

### 9.8 Holding e liberação (`Holds.cs`, `ReleaseNote`)
- Trade: exatamente 2 dias; compra na loja: exatamente 7 dias.
- Cada cópia em holding é casada com uma chegada (compra ou trade concluída) por id, série, ou a chegada mais nova do
  item até a primeira vez que o app a viu; sem chegada, a própria visão do app dá as duas datas possíveis.
- O selo da etapa mostra "Small libera qui 26/11, 18:27" (≈ quando estimado), "Small chega com a E0xx", ou "atualize as
  leituras" quando a data já passou. "Abrir trade" só liga depois que uma leitura confirma a liberação.

### 9.9 Descartar e voltar
- Descartar uma `Suggested`: apaga a etapa e registra `DismissedCopy` **por destinatária** (a cópia pode ir para outra);
  o plano é refeito na hora.
- Descartar `Opened/Sent/NeedsCheck`: vira `Discarded` (histórico); cópias livres.
- "Voltar ao plano" / "Voltar todas": remove o descarte e refaz. Mudar origens ou destinatárias em Configurar… limpa
  os descartes.

---

## 10. Concorrência e estado na UI

Tudo roda na thread da UI (WinForms) com `async/await`. Guardas:
- `_distributeBusy`: leituras da distribuição em curso (bloqueia "Abrir trade").
- `_assisting`: um script de página em execução (pré-seleção ou abrir trade recebida).
- `_locating`: conjunto de etapas sendo localizadas (evita busca duplicada).
- `_vault != vault` depois de cada `await`: o cofre pode ter sido bloqueado no meio; o fluxo aborta.
- `_robloxPauseUntil`: pausa global por 429.

Não há fila de trabalho, nem idempotência por chave, nem log de eventos separado do `History` da etapa.

---

## 11. Testes

`dotnet test tests/RbxSwitcher.Core.Tests` (325 testes, todos fictícios). Cobertura do Distribuir:
- **Planner**: liquidez/líquido/maior espaço; encaixe até 3; cópias em holding em etapa que espera; Small que chega com
  outra etapa; destinatária nunca dá o último Small; Small de sobra vai primeiro para quem ficaria zerada; descarte por
  destinatária; destinatárias escolhidas uma a uma; origem sem Plus; reserva conta só Smalls liberados.
- **ReadyCheck/Revalidate**: leituras velhas, cópias fora do lugar, trade feita fora do app, composição mudou.
- **Trades**: v1/v2, Smalls trocados, cópias iguais sem id, trade errada não desliga a certa, `Candidates` ignora trades
  de outras etapas.
- **PlanInventory**: atraso da Rolimons, teto pelas cópias próprias, chegada dentro da janela.
- **Holds**: datas por trade/compra/visão.
- Script de página: `tools/TradeAssistCheck` (Node, mocks HTML montados a partir da estrutura real; confere que o
  relatório bate com o que está na trade).

A camada App (`MainForm.Distribute.cs`) **não tem teste automatizado**; é validada em prévia no Wine
(`tools/UiPreview`) e no uso real.

---

## 12. Pontos fracos conhecidos e perguntas para a revisão

1. **Planejador guloso** (6.2). Vale um solver (bin-packing com restrições de Small por conta) ou uma busca local depois
   da passada gulosa? Critério a otimizar: líquido total distribuído? número de trades? equilíbrio entre contas?
2. **Smalls como recurso**: a prioridade "quem ficaria zerada" é local. Um modelo de fluxo de Smalls por rodada (quem
   precisa, quem tem sobra, quando cada um libera) evitaria exclusões evitáveis.
3. **`MinSmallsReserve` é só das origens**, mas a tela diz "Smalls que cada conta guarda". O "1 por destinatária" é
   constante de código. Separar em dois campos?
4. **Espaço depende de leituras frescas** (30 min). Erros de leitura viram bloqueio; está correto, mas um destinatário
   bloqueado some do plano sem aviso proativo.
5. **Preço**: RAP ou Rolimons, sem desconto por liquidez nem pelo tempo até vender. O líquido estimado pode ficar acima
   do que a venda real paga.
6. **Heurísticas de atraso da Rolimons** (`RolimonsLag`, `ArrivalGrace`) são janelas fixas.
7. **Pré-seleção por DOM**: depende de textos (pt/en), classes (`.is-unavailable`, `trade-inventory-*`) e do rótulo
   "Página N". Mudança de layout do Roblox quebra silenciosamente (mitigação atual: relatório honesto + estrutura salva).
8. **Sinais por interceptação de rede**: dependem do caminho `/send` e `/trades/{id}/accept` e de o corpo trazer `id`.
9. **Orquestração dentro do `MainForm`** (771 linhas, UI + fluxo + I/O): difícil de testar e de rodar sem tela.
10. **Sem trilha de auditoria** própria: só `History` por etapa e o `app.log`.

---

## 13. Margem para automação futura

Proposta de direção, **mantendo os portões humanos** da seção 2. O que pode ser automatizado sem tocar em envio/aceite:

| Hoje (manual) | Automatizável | Portão humano que continua |
|---|---|---|
| "Atualizar leituras" | Agendador: leituras periódicas respeitando 429 e horários | — |
| "Gerar sugestões" | Replanejar a cada leitura relevante (já existe `ReplanAfterChange`) | Revisar a sugestão |
| Saber quando um Small libera | Notificação no horário do `HoldClock` + leitura automática para ligar "Abrir trade" | — |
| "Abrir trade" | Fila de etapas prontas: abrir a próxima quando a anterior foi enviada | **Enviar no Roblox** (e 2FA) |
| Trocar para a destinatária | Já automático (`OpenDestinationAfterSend`) | **Aceitar no Roblox** |
| Conferir trades enviadas | Já automático (`CheckSentTradesAsync`, sinais) | `NeedsCheck` exige olhar |
| Localizar trade perdida | Rodar `Locate` sozinho para etapas `Opened` antigas | Confirmar ligação ambígua |

Mudanças estruturais que habilitam isso:

1. **Extrair um `DistributionEngine`** (Core ou camada de serviço) com o fluxo hoje no `MainForm.Distribute.cs`:
   `Refresh`, `Plan`, `Open(step)`, `OnSignal`, `Verify`, `Locate`. A UI passa a só exibir e disparar comandos.
   Permite teste de fluxo com relógio e API falsos.
2. **Comandos e eventos explícitos**: `StepOpened`, `TradeSent`, `TradeVerified`, `StepCompleted`… gravados num log
   de eventos no cofre. Dá auditoria, idempotência (o mesmo sinal duas vezes não aplica duas vezes) e reprocesso.
3. **Fila com estados de espera** (`WaitsForSmall`, `WaitsForRelease`, "aguardando leitura") e **horário de
   despertar** calculado pelo `HoldClock`.
4. **Política de agendamento** de leituras (orçamento de pedidos por minuto por conta, janelas, backoff) separada da UI.
5. **Interface de notificação** (status do app hoje; depois Windows toast ou outro canal) para os portões humanos:
   "E0xx pronta: abrir e enviar", "aceite em @x", "E0xx em conferência".
6. **Pré-seleção desacoplada**: contrato estável entre plano e script (já existe `TradeAssistPlan`), com detecção de
   versão da página e testes de regressão a partir de estruturas salvas.

Pedido para a revisão: avaliar a corretude do planejador e da conferência, propor melhorias de algoritmo (itens 1–5 da
seção 12) e um desenho do `DistributionEngine` que preserve as regras da seção 2.
