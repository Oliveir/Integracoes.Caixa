namespace Integracoes.Caixa;

// Configuração do Web Service de cobrança da CEF (SIGCB). Valores padrão conforme o manual
// "Webservice XML - Cobrança Bancária e Cobrança Híbrida - Pix" (jan/2023).
public sealed class CaixaCobrancaOptions
{
    public const string SectionName = "CobrancaCaixa";

    public string UrlManutencao { get; set; } =
        "https://barramento.caixa.gov.br/sibar/ManutencaoCobrancaBancaria/Boleto/Externo";

    public string UrlConsulta { get; set; } =
        "https://barramento.caixa.gov.br/sibar/ConsultaCobrancaBancaria/Boleto";

    // 3.0 = boleto convencional; 3.2 = boleto híbrido (com QR Code Pix).
    public string VersaoManutencao { get; set; } = "3.2";

    // O manual não informa a versão da consulta; 5.4 é a usada por implementações de mercado (ACBr).
    public string VersaoConsulta { get; set; } = "5.4";

    public bool BoletoHibrido { get; set; } = true;

    public string UsuarioServico { get; set; } = "SGCBS02P";

    public string SistemaOrigem { get; set; } = "SIGCB";

    // 99 = Outros (espécie usada nos exemplos do manual).
    public short TipoEspecie { get; set; } = 99;

    public int TimeoutSegundos { get; set; } = 60;
}
