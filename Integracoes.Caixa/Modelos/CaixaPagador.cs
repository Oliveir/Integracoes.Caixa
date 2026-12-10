namespace Integracoes.Caixa.Modelos;

// Pagador do boleto (cooperado). CpfCnpj só com dígitos: 11 = CPF, 14 = CNPJ.
public sealed record CaixaPagador(string CpfCnpj, string Nome, CaixaEndereco? Endereco = null);

public sealed record CaixaEndereco(string Logradouro, string Bairro, string Cidade, string Uf, string Cep);
