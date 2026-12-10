# Integracoes.Caixa

Biblioteca .NET para registrar, cancelar e consultar boletos na **Caixa Econômica Federal (CEF)** pelo Web Service de cobrança bancária (SIGCB), em SOAP/XML.

Suporta o **boleto híbrido** (boleto com QR Code Pix, leiaute 3.2) e a autenticação por **hash SHA-256**.

> Projeto independente, sem vínculo com a CAIXA. Para usar em produção, o beneficiário precisa ter um convênio de cobrança na CEF com o Web Service habilitado.

## Recursos

| Operação da CEF | Método | O que faz |
|---|---|---|
| `INCLUI_BOLETO` | `RegistrarAsync` | Registra o boleto e devolve linha digitável, código de barras, link do boleto e Pix copia-e-cola |
| `BAIXA_BOLETO` | `CancelarAsync` | Cancela o boleto no banco (não é registro de pagamento) |
| `CONSULTA_BOLETO` | `ConsultarAsync` | Devolve a situação do boleto (em aberto, liquidado, baixado), o valor pago e a data do pagamento |

Também traz:

- `CaixaAutenticacao`: calcula o hash do campo `AUTENTICACAO`.
- `CaixaNossoNumero`: gera e valida o nosso número de 17 dígitos (`14` + sequencial de 15 dígitos), para emissão pelo beneficiário.
- `CaixaHorarioServico`: diz se o Web Service está no horário de atendimento (dias úteis, das 8h às 22h).

## Requisitos

- .NET 8.
- Nenhum pacote NuGet: só `HttpClient`, `System.Xml.Linq` e `System.Security.Cryptography`.

## Estrutura

```text
Integracoes.Caixa/
  CaixaCobrancaClient.cs      cliente HTTP (implementa ICaixaCobrancaClient)
  CaixaCobrancaOptions.cs     configuração (URLs, versões, timeout)
  CaixaAutenticacao.cs        hash SHA-256 da autenticação
  CaixaNossoNumero.cs         geração do nosso número
  CaixaHorarioServico.cs      grade de horário do serviço
  Modelos/                    beneficiário, pagador, boleto e resultados
  Soap/                       montagem e leitura dos envelopes SOAP
Integracoes.Caixa.Tests/
  Xsd/                        XSD oficiais publicados pela CEF
  *Tests.cs                   testes xUnit
```

## Configuração

Os valores padrão de `CaixaCobrancaOptions` já apontam para o ambiente de produção da CEF:

```json
{
  "CobrancaCaixa": {
    "UrlManutencao": "https://barramento.caixa.gov.br/sibar/ManutencaoCobrancaBancaria/Boleto/Externo",
    "UrlConsulta": "https://barramento.caixa.gov.br/sibar/ConsultaCobrancaBancaria/Boleto",
    "VersaoManutencao": "3.2",
    "VersaoConsulta": "5.4",
    "BoletoHibrido": true,
    "UsuarioServico": "SGCBS02P",
    "SistemaOrigem": "SIGCB",
    "TipoEspecie": 99,
    "TimeoutSegundos": 60
  }
}
```

| Opção | Descrição |
|---|---|
| `VersaoManutencao` | `3.2` = boleto híbrido (com Pix); `3.0` = boleto convencional |
| `BoletoHibrido` | Envia `TIPO = HIBRIDO` no registro. Use junto com a versão 3.2 |
| `TipoEspecie` | Espécie do título (`99` = outros) |
| `TimeoutSegundos` | Tempo máximo de cada chamada |

## Uso

### Registro no ASP.NET Core

```csharp
using Integracoes.Caixa;

var options = builder.Configuration
    .GetSection(CaixaCobrancaOptions.SectionName)
    .Get<CaixaCobrancaOptions>() ?? new CaixaCobrancaOptions();

builder.Services.AddSingleton(options);
builder.Services.AddHttpClient<ICaixaCobrancaClient, CaixaCobrancaClient>();
```

### Registrar um boleto

```csharp
using Integracoes.Caixa;
using Integracoes.Caixa.Modelos;

// Convênio: código do beneficiário (até 7 dígitos), CNPJ e agência (4 dígitos, sem DV).
var beneficiario = new CaixaBeneficiario(1234567, "12345678000195", "1234");

var pagador = new CaixaPagador(
    "12345678909",
    "Fulano de Tal",
    new CaixaEndereco("Rua Exemplo 100", "Centro", "Sao Paulo", "SP", "01001000"));

var boleto = new CaixaRegistroBoleto(
    NossoNumero: CaixaNossoNumero.Gerar(1),  // 14000000000000001
    NumeroDocumento: "1001",                 // até 11 caracteres
    DataEmissao: DateTime.Today,
    DataVencimento: DateTime.Today.AddDays(10),
    Valor: 150.00m,
    Pagador: pagador,
    JurosPorDia: 0.10m,                      // null = isento de juros
    DiasDevolucao: 60);                      // a CEF cancela sozinha após 60 dias do vencimento

var resultado = await client.RegistrarAsync(beneficiario, boleto);

if (resultado.Sucesso)
{
    Console.WriteLine(resultado.LinhaDigitavel);
    Console.WriteLine(resultado.UrlBoleto);
    Console.WriteLine(resultado.PixCopiaECola);
}
else
{
    // Recusa da CEF, ex.: "(35) BENEFICIARIO INFORMADO NAO CADASTRADO".
    Console.WriteLine($"{resultado.CodigoRetorno} - {resultado.Mensagem}");
}
```

### Consultar e cancelar

```csharp
var consulta = await client.ConsultarAsync(beneficiario, boleto.NossoNumero);

if (consulta.Situacao == CaixaSituacaoBoleto.Liquidado)
    Console.WriteLine($"Pago {consulta.ValorPago:C} em {consulta.DataHoraPagamento:dd/MM/yyyy}");

var cancelamento = await client.CancelarAsync(beneficiario, boleto.NossoNumero);
```

## Tratamento de erros

| Situação | Como chega |
|---|---|
| A CEF recusou a operação (dados inválidos, convênio sem autorização, boleto já baixado etc.) | Resultado com `Sucesso = false`, `CodigoRetorno` e `Mensagem` da própria CEF |
| Falha técnica (rede, timeout, HTTP de erro, SOAP Fault, resposta ilegível) | `CaixaComunicacaoException`. A operação pode ser tentada de novo |

Se a resposta de um registro ou cancelamento se perder, a nova tentativa pode ser recusada porque a operação já foi feita. Antes de tratar a recusa como erro, consulte o boleto.

## Autenticação

O campo `AUTENTICACAO` é o SHA-256, em Base64, de uma cadeia de 61 posições:

| Parte | Tamanho |
|---|---|
| Código do beneficiário | 7 |
| Nosso número | 17 |
| Vencimento (`DDMMAAAA`) | 8 |
| Valor em centavos | 15 |
| CPF/CNPJ do beneficiário | 14 |

Na consulta e no cancelamento, o vencimento e o valor vão zerados. O `CaixaCobrancaClient` calcula o hash sozinho; `CaixaAutenticacao.Calcular` fica exposto para conferência.

## Testes

```bash
dotnet test
```

Os testes:

- validam os envelopes SOAP gerados contra os **XSD oficiais** da CEF (pasta `Integracoes.Caixa.Tests/Xsd`);
- conferem o hash de autenticação, o nosso número, a formatação de texto e a leitura das respostas;
- simulam o HTTP, sem chamar a CEF.

Os XSD vêm dos WSDL públicos da CEF:

- `https://barramento.caixa.gov.br/sibar/ManutencaoCobrancaBancaria/Boleto/Externo?wsdl`
- `https://barramento.caixa.gov.br/sibar/ConsultaCobrancaBancaria/Boleto?wsdl`

## Limitações

- Não cobre a autenticação por token (versão 4.0 do leiaute).
- Não trata arquivos CNAB (remessa e retorno).
- Não conhece feriados: em feriado bancário a CEF recusa a chamada.
- A versão `5.4` da consulta não consta no manual; é a usada por implementações de mercado.
- Os textos enviados são normalizados: maiúsculas, sem acento e só com os caracteres aceitos pela CEF.
