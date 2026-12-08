using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Equipe.Entities;
using Sistema.Domain.Estoque.Entities;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Contrato de trabalho e anexos da admissão (minuta EcoGranel 07/12/2026), preenchidos com os dados do
/// processo. Os documentos "digitais" são lidos e aceitos pela candidata no link (o texto aceito fica gravado);
/// os "impressos" (recibo de uniformes, regulamento de premiação) saem para imprimir.</summary>
public static class AdmissaoDocumentos
{
    public record Doc(string Chave, string Titulo, string Html, bool Digital);

    public static readonly string[] Politicas =
    [
        "Regulamento interno e código de conduta",
        "Procedimentos de atendimento e relacionamento com clientes",
        "Procedimentos de higiene, manipulação e segurança dos alimentos",
        "Rotina de conferência de validade, lote, armazenamento e retirada de produtos",
        "Procedimentos de caixa, pesagem, recebimento e fechamento",
        "Política de uso de celular, sistemas, senhas e equipamentos",
        "Aviso de privacidade de empregados e regras LGPD",
        "Política de prevenção ao assédio, discriminação e retaliação",
        "Orientações de SST, riscos ocupacionais, emergência e canal de comunicação",
    ];

    private static readonly CultureInfo Br = new("pt-BR");
    private static string E(string? s) => WebUtility.HtmlEncode(s ?? "");
    private static string Campo(string? s, string faltando = "[não informado]") =>
        string.IsNullOrWhiteSpace(s) ? $"<span class=\"falta\">{faltando}</span>" : E(s.Trim());
    private static string D(DateTime d) => d.ToString("dd/MM/yyyy");
    private static string Cnpj(string c) { var d = new string((c ?? "").Where(char.IsDigit).ToArray());
        return d.Length == 14 ? $"{d[..2]}.{d[2..5]}.{d[5..8]}/{d[8..12]}-{d[12..]}" : c ?? ""; }
    private static string Cpf(string c) => c.Length == 11 ? $"{c[..3]}.{c[3..6]}.{c[6..9]}-{c[9..]}" : c;

    /// <summary>(dias do 1º período, dias da prorrogação) ou null se não tem experiência.</summary>
    public static (int, int)? Experiencia(string? p)
    {
        if (string.IsNullOrWhiteSpace(p) || p.StartsWith("Sem", StringComparison.OrdinalIgnoreCase)) return null;
        var partes = p.Split('+');
        if (!int.TryParse(partes[0], out var a)) return null;
        var b = partes.Length > 1 && int.TryParse(partes[1], out var x) ? x : 0;
        return (a, b);
    }

    public static List<Doc> Gerar(AdmissaoProcesso p, Empresa emp, LocalEstoque? loja)
    {
        Dictionary<string, JsonElement> d = new();
        try { if (!string.IsNullOrWhiteSpace(p.DadosJson)) d = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(p.DadosJson) ?? new(); } catch { }
        string V(string k) => d.TryGetValue(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

        var razao = E(emp.RazaoSocial.Replace("COGRANEL", "ECOGRANEL").Replace("EECOGRANEL", "ECOGRANEL"));
        var sedeEnd = $"{E(emp.Logradouro)}, nº {E(emp.Numero)}{(string.IsNullOrWhiteSpace(emp.Complemento) ? "" : ", " + E(emp.Complemento))}, Bairro {E(emp.Bairro)}, {E(emp.Cidade)}/{E(emp.Uf)}, CEP {E(emp.Cep)}";
        var lojaEnd = loja is null ? "[unidade]" : string.IsNullOrWhiteSpace(loja.Logradouro)
            ? $"{E(loja.Nome)}"
            : $"{E(loja.Nome)} – {E(loja.Logradouro)}, nº {E(loja.Numero)}{(string.IsNullOrWhiteSpace(loja.Complemento) ? "" : ", " + E(loja.Complemento))}, {E(loja.Bairro)}, {E(loja.Cidade)}/{E(loja.Uf)}";
        var cidadeAss = E(loja?.Cidade ?? emp.Cidade) + "/" + E(loja?.Uf ?? emp.Uf);
        var nome = E(p.Nome.ToUpper(Br));
        var cargo = E(p.Cargo.ToUpper(Br));
        var endEmp = string.IsNullOrWhiteSpace(V("logradouro")) ? Campo(null, "[endereço]")
            : $"{E(V("logradouro"))}, nº {E(V("numero"))}{(string.IsNullOrWhiteSpace(V("complemento")) ? "" : ", " + E(V("complemento")))}, Bairro {E(V("bairro"))}, {E(V("cidade"))}/{E(V("uf"))}, CEP {E(V("cep"))}";
        var nacionalidade = string.IsNullOrWhiteSpace(V("nacionalidade")) ? "brasileira" : V("nacionalidade").ToLower(Br);
        var estadoCivil = string.IsNullOrWhiteSpace(V("estadoCivil")) ? "[estado civil]" : V("estadoCivil").ToLower(Br);
        var repr = Campo(p.Representante, "[representante legal]");
        var qualif = $"{nome}, {E(nacionalidade)}, {E(estadoCivil)}, {E(p.Cargo.ToLower(Br))}, RG nº {Campo(V("rg"))}, CPF nº {Cpf(p.Cpf)}, {(V("ctpsTipo").StartsWith("Física") && !string.IsNullOrWhiteSpace(V("ctpsNumero")) ? $"CTPS nº {E(V("ctpsNumero"))} série {E(V("ctpsSerie"))}/{E(V("ctpsUf"))}" : "CTPS Digital")}, NIS/PIS nº {Campo(V("pis"), "[a cadastrar]")}, residente à {endEmp}";
        var cab = $"<p class=\"empresa\">{razao}</p>";
        var partesTxt = $@"<h3>QUALIFICAÇÃO DAS PARTES</h3>
<p><b>EMPREGADORA:</b> {razao}, pessoa jurídica de direito privado, inscrita no CNPJ sob nº {Cnpj(emp.Cnpj)}, com sede na {sedeEnd}, neste ato representada por {repr}, doravante EMPREGADORA.</p>
<p><b>EMPREGADO(A):</b> {qualif}, doravante EMPREGADO(A).</p>";
        var exp = Experiencia(p.PeriodoExperiencia);
        var docs = new List<Doc>();

        // ---------------- CONTRATO ----------------
        string clausula1;
        string titulo;
        if (exp is { } e)
        {
            var fim1 = p.DataAdmissao.AddDays(e.Item1 - 1);
            var fim2 = fim1.AddDays(e.Item2);
            titulo = "CONTRATO INDIVIDUAL DE TRABALHO<br>A TÍTULO DE EXPERIÊNCIA, CONVERSÍVEL EM PRAZO INDETERMINADO";
            clausula1 = $@"<h3>CLÁUSULA 1 – ADMISSÃO, EXPERIÊNCIA E REGISTRO</h3>
<p>1.1. O(A) EMPREGADO(A) é admitido(a) em {D(p.DataAdmissao)}, a título de experiência, pelo prazo de {e.Item1} ({Extenso(e.Item1)}) dias, de {D(p.DataAdmissao)} a {D(fim1)}, para exercer a função de {cargo}, mediante registro regular nos sistemas oficiais e anotação dos dados contratuais pertinentes.</p>
{(e.Item2 > 0 ? $"<p>1.2. Não havendo manifestação em contrário de qualquer das partes até o término do primeiro período, o contrato de experiência fica prorrogado automaticamente, uma única vez, por mais {e.Item2} ({Extenso(e.Item2)}) dias, até {D(fim2)}, totalizando no máximo 90 (noventa) dias, nos termos dos arts. 445, parágrafo único, e 451 da CLT.</p>" : "<p>1.2. O prazo de experiência não será prorrogado e não poderá exceder 90 (noventa) dias (art. 445, parágrafo único, da CLT).</p>")}
<p>1.3. Continuando a prestação de serviços após o término do prazo de experiência{(e.Item2 > 0 ? ", incluída a prorrogação," : "")} sem rescisão, o contrato passa automaticamente a vigorar por prazo indeterminado, regido pelas mesmas cláusulas deste instrumento, independentemente de novo documento.</p>
<p>1.4. A rescisão antecipada do contrato de experiência, sem justa causa, observará as indenizações dos arts. 479 e 480 da CLT. Este contrato não contém cláusula assecuratória do direito recíproco de rescisão antecipada (art. 481 da CLT).</p>
<p>1.5. O local inicial de trabalho será a unidade {lojaEnd}, sem prejuízo de transferências permitidas pela legislação, observados os arts. 469 e seguintes da CLT, necessidade do serviço, ausência de prejuízo ilícito e pagamento de adicionais legalmente devidos.</p>";
        }
        else
        {
            titulo = "CONTRATO INDIVIDUAL DE TRABALHO<br>POR PRAZO INDETERMINADO";
            clausula1 = $@"<h3>CLÁUSULA 1 – ADMISSÃO, PRAZO E REGISTRO</h3>
<p>1.1. O(A) EMPREGADO(A) é admitido(a) em {D(p.DataAdmissao)}, por prazo indeterminado, para exercer a função de {cargo}, mediante registro regular nos sistemas oficiais e anotação dos dados contratuais pertinentes.</p>
<p>1.2. Não há período de experiência neste contrato.</p>
<p>1.3. O local inicial de trabalho será a unidade {lojaEnd}, sem prejuízo de transferências permitidas pela legislação, observados os arts. 469 e seguintes da CLT, necessidade do serviço, ausência de prejuízo ilícito e pagamento de adicionais legalmente devidos.</p>";
        }

        var salario = p.Salario.ToString("N2", Br);
        var contrato = $@"{cab}<h2>{titulo}</h2>
<p class=""sub"">Função: {cargo} | Jornada contratual: 40 horas semanais | Escala: 5x2</p>
{partesTxt}
<p>As partes celebram o presente contrato, regido pela Constituição Federal, CLT, legislação complementar, normas regulamentadoras e instrumentos coletivos aplicáveis, mediante as cláusulas seguintes.</p>
{clausula1}
<h3>CLÁUSULA 2 – FUNÇÃO E ATRIBUIÇÕES</h3>
<p>O(A) EMPREGADO(A) exercerá a função de {cargo}, realizando, conforme treinamento, aptidão e orientações lícitas da EMPREGADORA: atendimento e orientação ao cliente; apresentação e oferta de produtos; pesagem, fracionamento e embalagem de produtos a granel; reposição, organização e identificação de mercadorias; conferência de preços, lotes e validades; limpeza e higienização de área, utensílios e equipamentos de uso da função; apoio em recebimento e conferência de mercadorias; inventários; operação de caixa e recebimento de pagamentos quando escalado(a) e treinado(a); e demais tarefas conexas e compatíveis com a condição pessoal e qualificação do(a) EMPREGADO(A).</p>
<p>2.1. A distribuição de tarefas observará a legislação, normas sanitárias, segurança do trabalho, treinamento e limites da função. Este contrato não autoriza alteração lesiva, desvio ilícito, exigência de atividade para a qual não haja capacitação ou supressão de direitos previstos em lei ou norma coletiva.</p>
<p>2.2. A operação de caixa poderá ocorrer em escala. O pagamento de quebra de caixa, gratificação ou adicional será observado quando e na forma em que for devido por lei ou pela convenção/acordo coletivo aplicável, inclusive requisitos de habitualidade, responsabilidade e critérios de pagamento. A empresa não realizará descontos automáticos por diferenças de caixa.</p>
<h3>CLÁUSULA 3 – DEVERES OPERACIONAIS E PADRÃO DE ATENDIMENTO</h3>
<p>Constituem deveres funcionais, dentro da jornada e das condições de trabalho: cumprir rotinas de reposição e organização; manter áreas e utensílios limpos; conferir validade, integridade, identificação e condições de armazenamento; retirar de venda e comunicar imediatamente produtos vencidos, avariados, contaminados ou suspeitos; observar procedimentos de pesagem, etiquetagem, caixa e recebimento; atender clientes com cordialidade, respeito e sem discriminação; comunicar rupturas, divergências, acidentes, riscos, reclamações e irregularidades; e seguir procedimentos escritos e treinamentos da empresa.</p>
<p>3.1. O(A) EMPREGADO(A) não deverá ocultar falhas, alterar registros, manipular datas, preços ou informações de produtos, nem colocar à venda mercadoria cuja segurança ou validade esteja comprometida.</p>
<p>3.2. A EMPREGADORA fornecerá orientações, recursos e treinamento compatíveis com as tarefas. O descumprimento será apurado individualmente, com consideração da gravidade, intenção, circunstâncias, histórico e proporcionalidade.</p>
<h3>CLÁUSULA 4 – HIGIENE, ALIMENTOS E SEGURANÇA</h3>
<p>O(A) EMPREGADO(A) deverá observar boas práticas de higiene e manipulação de alimentos, normas sanitárias aplicáveis, procedimentos internos, orientações de saúde ocupacional e uso correto dos EPIs e uniformes fornecidos quando exigidos. Deverá manter higiene pessoal compatível com a atividade, proteger alimentos contra contaminação e comunicar imediatamente qualquer condição que possa comprometer a segurança dos produtos.</p>
<p>4.1. A EMPREGADORA fornecerá gratuitamente os EPIs exigidos para os riscos identificados, orientará sobre uso, guarda e conservação e manterá os registros pertinentes. O(A) EMPREGADO(A) deverá utilizar os equipamentos, comunicar defeitos e participar dos treinamentos e exames ocupacionais legalmente exigidos.</p>
<p>4.2. A EMPREGADORA deverá implementar e manter o Gerenciamento de Riscos Ocupacionais (GRO), formalizado por meio do PGR quando exigível, incluindo identificação de perigos, avaliação e classificação dos riscos, inventário de riscos ocupacionais, plano de ação, implementação das medidas preventivas e acompanhamento de sua eficácia. A gestão deverá abranger os fatores de risco psicossociais relacionados ao trabalho, nos termos do capítulo 1.5 da NR-1, em integração com a Avaliação Ergonômica Preliminar (AEP) prevista na NR-17. A obrigação não se considera cumprida apenas pela inclusão desta cláusula no contrato.</p>
<p>4.3. Para fins de prevenção, a EMPREGADORA deverá identificar e avaliar, de forma contínua e participativa, fatores de risco psicossociais relacionados à organização e às condições do trabalho, tais como sobrecarga e ritmo excessivo, metas incompatíveis com os recursos disponíveis, falta de clareza de papéis, baixa autonomia, falhas de comunicação ou apoio, conflitos persistentes, violência, assédio moral ou sexual, discriminação, exposição a clientes agressivos e jornadas/escala que possam comprometer a recuperação e o descanso. A avaliação deverá considerar a realidade de cada unidade, atividade, equipe e turno, sem presumir que a mera existência de metas ou cobrança legítima constitua, por si só, risco psicossocial.</p>
<p>4.4. A EMPREGADORA adotará medidas preventivas e corretivas proporcionais aos riscos identificados, que poderão incluir revisão da distribuição de tarefas e dimensionamento de equipe, adequação de metas e ritmo, pausas e organização de jornadas, definição clara de responsabilidades, capacitação de gestores, melhoria da comunicação e dos recursos de trabalho, prevenção e apuração de assédio e violência, apoio ao trabalhador e acompanhamento da eficácia das medidas.</p>
<p>4.5. O(A) EMPREGADO(A) poderá participar das ações de identificação de perigos e avaliação dos riscos, por meio de consultas, reuniões, entrevistas, observações participativas ou outros meios adequados, podendo comunicar situações de risco ao gestor ou ao canal interno indicado. A participação deverá ser realizada sem retaliação, constrangimento ou prejuízo ao trabalhador.</p>
<p>4.6. A avaliação dos fatores psicossociais deverá focalizar as condições e a organização do trabalho, e não o diagnóstico clínico individual do empregado. Informações pessoais eventualmente coletadas serão tratadas com finalidade legítima, acesso restrito, confidencialidade e observância da LGPD. Questionários isolados ou a aceitação deste contrato não substituem a avaliação técnica, a AEP, o inventário de riscos, o plano de ação e a comprovação da implementação das medidas.</p>
<p>4.7. O(A) EMPREGADO(A) deverá comunicar, sempre que possível, situações de sobrecarga persistente, conflitos, assédio, violência, falta de recursos ou outras condições que possam afetar a saúde e a segurança. A comunicação de boa-fé não poderá gerar retaliação. A empresa deverá receber, registrar, avaliar e encaminhar o relato com discrição, imparcialidade e proteção das pessoas envolvidas.</p>
<h3>CLÁUSULA 5 – JORNADA, ESCALA 5X2 E INTERVALOS</h3>
<p>A jornada contratual será de 40 (quarenta) horas semanais, distribuídas em 5 (cinco) dias de trabalho por semana, em escala 5x2, com 2 (dois) dias de descanso semanal, consecutivos ou não, conforme escala de revezamento previamente comunicada, assegurada a coincidência periódica do repouso semanal com o domingo, observada a legislação vigente e a norma coletiva aplicável.</p>
<p>5.1. Como referência, a jornada ordinária será de 8 (oito) horas por dia, em horários definidos em escala previamente comunicada, com intervalo intrajornada mínimo legal. Para jornada superior a 6 horas, será concedido intervalo de, no mínimo, 1 (uma) hora, salvo hipótese legal ou coletiva válida que autorize duração diversa. O intervalo não integra a jornada, quando regularmente usufruído.</p>
<p>5.2. Os horários de entrada, saída e intervalo serão os da escala de trabalho publicada no sistema da EMPREGADORA, da qual o(a) EMPREGADO(A) dá ciência no próprio sistema. A escala poderá variar conforme necessidade operacional, respeitados aviso razoável, limites legais, descanso entre jornadas, descanso semanal e regras coletivas.</p>
<p>5.3. Em razão do funcionamento do comércio aos sábados, domingos e, quando permitido, feriados, poderá haver trabalho nesses dias, com folgas em outros dias da semana e revezamento. A escala deverá assegurar os descansos semanais, a coincidência periódica do repouso com o domingo e os requisitos específicos do comércio previstos na legislação e na CCT. Trabalho em feriados dependerá do atendimento dos requisitos legais, coletivos e administrativos aplicáveis.</p>
<p>5.4. A EMPREGADORA manterá controle de jornada fidedigno, quando legalmente exigido ou adotado, e o(a) EMPREGADO(A) deverá registrar pessoalmente os horários efetivamente trabalhados, inclusive intervalos, sem marcações por terceiros ou ajustes fictícios. Divergências deverão ser comunicadas imediatamente.</p>
<p>5.5. A prestação de horas extras depende de necessidade e autorização da gestão, sem que a falta de autorização dispense o registro e o tratamento legal do tempo efetivamente trabalhado. Serão respeitados os limites legais e o adicional mínimo legal ou mais benéfico previsto em norma coletiva.</p>
<h3>CLÁUSULA 6 – BANCO DE HORAS E COMPENSAÇÃO</h3>
<p>A adoção de banco de horas dependerá de acordo individual escrito específico, constante do ANEXO I, e será aplicada somente na extensão permitida pela CLT e pela convenção/acordo coletivo vigente para o estabelecimento e a categoria.</p>
<p>6.1. Quando pactuado por acordo individual escrito nos termos do art. 59, § 5º, da CLT, o período de compensação não ultrapassará 6 (seis) meses. A compensação no mesmo mês poderá observar o art. 59, § 6º, da CLT. Se a norma coletiva exigir condição mais específica ou mais favorável, prevalecerá a regra aplicável.</p>
<p>6.2. O saldo será registrado de forma transparente, com demonstrativo acessível ao(à) EMPREGADO(A), indicando créditos, débitos, datas e compensações. A EMPREGADORA não poderá lançar como débito ausências justificadas ou períodos que a lei considere tempo de serviço.</p>
<p>6.3. Horas não compensadas no prazo legal ou na rescisão serão pagas como extraordinárias, com os adicionais aplicáveis, observada a remuneração pertinente. A compensação não poderá ultrapassar os limites diários legais nem reduzir os descansos obrigatórios.</p>
<h3>CLÁUSULA 7 – REMUNERAÇÃO E PAGAMENTO</h3>
<p>Pelos serviços, a EMPREGADORA pagará salário-base mensal bruto de R$ {salario} ({ExtensoReais(p.Salario)}), nunca inferior ao piso aplicável à função, jornada e enquadramento da empresa, observadas as regras de proporcionalidade válidas, reajustes e demais direitos previstos em lei e norma coletiva.</p>
<p>7.1. O pagamento será efetuado até o quinto dia útil do mês subsequente ao vencido, por meio permitido e com demonstrativo discriminado. Serão efetuados apenas descontos legais ou autorizados de forma válida, com observância do art. 462 da CLT.</p>
<p>7.2. Benefícios como vale-transporte, alimentação/refeição, assistência ou convênios serão concedidos conforme legislação, adesão e regras próprias. Descontos de coparticipação dependerão de base legal, autorização válida quando exigida e informação prévia ao(à) EMPREGADO(A).</p>
<h3>CLÁUSULA 8 – PREMIAÇÃO POR DESEMPENHO</h3>
<p>A EMPREGADORA poderá instituir programa de PRÊMIOS por liberalidade, mediante regulamento escrito, com critérios objetivos, período de apuração, indicadores, forma de aferição, elegibilidade, valor ou fórmula de cálculo e data de pagamento.</p>
<p>8.1. Para que o pagamento seja tratado como prêmio não salarial, deverá corresponder a desempenho superior ao ordinariamente esperado, nos termos do art. 457, §§ 2º e 4º, da CLT, e não substituir salário, comissão, adicional ou parcela legal/coletiva. O nome atribuído à verba não prevalece sobre sua natureza real.</p>
<p>8.2. O regulamento poderá ser alterado para períodos futuros, com comunicação prévia, preservados valores já adquiridos e direitos legalmente assegurados. A empresa manterá evidências dos critérios, resultados e pagamentos. A simples assiduidade ou execução normal das tarefas, isoladamente, não será tratada automaticamente como desempenho extraordinário.</p>
<p>8.3. Este contrato não garante pagamento fixo, mínimo ou habitual de prêmio. Se a prática concreta configurar parcela salarial, serão observados os efeitos legais correspondentes.</p>
<h3>CLÁUSULA 9 – CAIXA, VALORES E EQUIPAMENTOS</h3>
<p>Quando escalado(a) e treinado(a), o(a) EMPREGADO(A) poderá operar caixa, terminais, balanças, leitores e sistemas. Deverá seguir os procedimentos de abertura, fechamento, conferência, registro e prestação de contas, comunicando imediatamente divergências.</p>
<p>9.1. A EMPREGADORA deverá disponibilizar procedimento de conferência e oportunidade de manifestação do(a) EMPREGADO(A). Diferenças de caixa, perdas, avarias ou danos não gerarão desconto automático. Qualquer desconto observará estritamente o art. 462, § 1º, da CLT, a prova do fato, o nexo, o elemento subjetivo quando exigido, a autorização válida e a norma coletiva.</p>
<p>9.2. O(A) EMPREGADO(A) deverá zelar pelos bens e equipamentos e comunicar defeitos. Desgaste natural, risco normal da atividade e prejuízo não imputável ao(à) empregado(a) não poderão ser transferidos ao trabalhador.</p>
<h3>CLÁUSULA 10 – CONDUTA, CELULAR E SISTEMAS</h3>
<p>Durante a jornada, o uso de celular particular e dispositivos pessoais deverá respeitar as regras internas de segurança, atendimento e higiene. A empresa poderá restringir o uso pessoal durante o trabalho, permitindo-o nos intervalos e em situações urgentes ou autorizadas, sem impedir comunicações legalmente protegidas.</p>
<p>10.1. É vedado compartilhar senhas, utilizar credenciais de terceiros, acessar dados sem necessidade funcional, instalar programas não autorizados, fotografar ou copiar dados de clientes/fornecedores para fins particulares, ou utilizar sistemas da empresa para finalidade ilícita.</p>
<p>10.2. A EMPREGADORA informará as regras de monitoramento de sistemas e equipamentos corporativos, com finalidade legítima, necessidade, transparência e respeito à privacidade. Não haverá monitoramento de dispositivos pessoais sem base legal e informação adequada.</p>
<h3>CLÁUSULA 11 – CONFIDENCIALIDADE E PROTEÇÃO DE DADOS</h3>
<p>O(A) EMPREGADO(A) manterá sigilo sobre informações comerciais, operacionais, financeiras, listas de fornecedores, custos, estratégias, credenciais e dados pessoais a que tiver acesso em razão do trabalho. O dever não impede denúncias de irregularidades, exercício de direitos, comunicação a autoridades ou cumprimento de obrigação legal.</p>
<p>11.1. Dados pessoais do(a) EMPREGADO(A) serão tratados pela EMPREGADORA para finalidades relacionadas à contratação, execução do vínculo, cumprimento de obrigações legais/regulatórias, exercício regular de direitos e demais bases legais pertinentes da LGPD. Este contrato não constitui consentimento genérico para qualquer tratamento.</p>
<p>11.2. O(A) EMPREGADO(A) deverá acessar e utilizar dados de clientes, fornecedores e colegas apenas para tarefas autorizadas, manter sigilo, adotar medidas de segurança e comunicar imediatamente perda, acesso indevido, envio equivocado ou incidente de dados.</p>
<p>11.3. As regras detalhadas de privacidade, canais de contato, prazos de retenção e direitos dos titulares constarão de aviso de privacidade interno, entregue ao(à) EMPREGADO(A).</p>
<h3>CLÁUSULA 12 – USO DE IMAGEM E VOZ</h3>
<p>A captação de imagem em ambientes de trabalho para segurança, documentação de atividades ou finalidades institucionais legítimas será informada e observará a legislação aplicável, necessidade e proporcionalidade. O uso promocional/publicitário identificável da imagem ou voz do(a) EMPREGADO(A), especialmente em redes sociais e campanhas externas, dependerá de autorização específica, destacada e separada, com indicação de finalidade, meios, prazo e possibilidade de revogação para usos futuros, sem prejuízo por recusa.</p>
<h3>CLÁUSULA 13 – TREINAMENTO, REGULAMENTO E MEDIDAS DISCIPLINARES</h3>
<p>O(A) EMPREGADO(A) compromete-se a participar dos treinamentos necessários à função e a observar o regulamento interno, procedimentos operacionais, políticas de higiene, segurança, prevenção de assédio e proteção de dados, desde que disponibilizados e compatíveis com a lei.</p>
<p>13.1. Eventual infração será apurada de forma individualizada. As medidas disciplinares poderão incluir orientação, advertência, suspensão e, nas hipóteses legalmente configuradas, rescisão por justa causa, observados gravidade, proporcionalidade, imediatidade, histórico, prova, vedação de dupla punição e os requisitos do art. 482 da CLT. Nenhuma conduta será considerada justa causa automática apenas por previsão contratual.</p>
<p>13.2. A EMPREGADORA manterá canal para comunicação de assédio, discriminação, violência, riscos, irregularidades sanitárias ou de segurança, vedada retaliação contra relato feito de boa-fé.</p>
<h3>CLÁUSULA 14 – UNIFORMES, EPIs E MATERIAIS</h3>
<p>Uniformes, EPIs e materiais necessários serão fornecidos conforme exigências legais e riscos da atividade. A entrega será registrada no ANEXO II. O(A) EMPREGADO(A) deverá utilizar, higienizar quando for sua responsabilidade, conservar e devolver itens reutilizáveis ao término do vínculo, ressalvado desgaste natural. Não haverá desconto automático por não devolução ou dano, aplicando-se os requisitos legais.</p>
<h3>CLÁUSULA 15 – TRANSFERÊNCIA ENTRE UNIDADES</h3>
<p>A EMPREGADORA poderá organizar a prestação de serviços em suas unidades atuais ou futuras, dentro dos limites dos arts. 469 e seguintes da CLT, da legislação aplicável e das normas coletivas territoriais. A unidade de lotação, endereço, necessidade de deslocamento, despesas e eventual adicional legal serão formalizados quando houver mudança.</p>
<p>15.1. A abrangência empresarial deste contrato não significa autorização irrestrita para transferência, mudança de domicílio, alteração prejudicial de condições ou imposição de despesas ao(à) EMPREGADO(A). Cada unidade observará a convenção coletiva correspondente à sua base territorial e categoria.</p>
<h3>CLÁUSULA 16 – AFASTAMENTOS, FÉRIAS E RESCISÃO</h3>
<p>Férias, repousos, licenças, afastamentos, estabilidade provisória, aviso-prévio e verbas rescisórias serão concedidos e pagos conforme a legislação e os instrumentos coletivos aplicáveis. A rescisão observará os prazos, documentos, exames e procedimentos legais.</p>
<p>16.1. O contrato poderá ser rescindido por qualquer das partes, nas modalidades e condições previstas em lei. A presente cláusula não cria renúncia a direitos rescisórios nem limita garantias legais.</p>
<h3>CLÁUSULA 17 – NORMAS COLETIVAS E DISPOSIÇÕES FINAIS</h3>
<p>Aplicam-se ao vínculo os instrumentos coletivos vigentes que efetivamente abrangerem a atividade econômica, categoria profissional, estabelecimento e base territorial de prestação de serviços. A EMPREGADORA identificará e observará a CCT/ACT aplicável a cada unidade, inclusive pisos, reajustes, adicionais, quebra de caixa, domingos, feriados, banco de horas e benefícios.</p>
<p>17.1. A nulidade ou invalidade de uma disposição não prejudicará as demais, devendo a disposição ser interpretada ou substituída de modo compatível com a legislação.</p>
<p>17.2. Este contrato não afasta direitos indisponíveis nem autoriza renúncia antecipada a direitos trabalhistas. Casos omissos serão regidos pela legislação e norma coletiva aplicáveis.</p>
<p>17.3. Eventuais controvérsias serão submetidas à Justiça do Trabalho, observadas as regras legais de competência territorial, sem eleição contratual de foro que as contrarie.</p>
<h3>CLÁUSULA 18 – FORMALIZAÇÃO ELETRÔNICA</h3>
<p>As partes manifestam sua concordância com este contrato e seus anexos por meio eletrônico: o(a) EMPREGADO(A), por aceite registrado no sistema da EMPREGADORA, com data, hora, endereço IP, navegador e código de verificação da versão do documento; e a EMPREGADORA, pela aprovação registrada no mesmo sistema por seu representante. As partes reconhecem a validade e a integridade deste meio de formalização, nos termos do art. 10, § 2º, da Medida Provisória nº 2.200-2/2001, ficando cópia integral à disposição do(a) EMPREGADO(A).</p>
<p class=""local"">{cidadeAss}, {D(p.DataAdmissao)}.</p>";
        docs.Add(new("contrato", exp is null ? "Contrato de Trabalho" : "Contrato de Trabalho (experiência)", contrato, true));

        // ---------------- ANEXO I – BANCO DE HORAS (opcional) ----------------
        if (p.BancoHoras)
            docs.Add(new("anexo1", "Anexo I – Banco de horas", $@"{cab}<h2>ANEXO I – ACORDO INDIVIDUAL ESCRITO DE BANCO DE HORAS</h2>
<p><b>EMPREGADORA:</b> {razao}. <b>EMPREGADO(A):</b> {nome}, CPF {Cpf(p.Cpf)}, unidade {E(loja?.Nome)}.</p>
<p>1. As partes pactuam banco de horas nos termos do art. 59 da CLT, observado o período máximo de compensação de 6 (seis) meses para acordo individual escrito, salvo regra coletiva aplicável que estabeleça condição diversa ou mais favorável.</p>
<p>2. Somente serão lançadas horas efetivamente trabalhadas além da jornada contratual, devidamente registradas. Atrasos, saídas antecipadas e ausências somente poderão ser lançados como débito quando legalmente admissíveis, devidamente justificados e sem violar hipóteses de abono legal.</p>
<p>3. A EMPREGADORA fornecerá demonstrativo mensal individualizado com data, quantidade de horas, origem do crédito/débito, compensações e saldo atualizado. O(A) EMPREGADO(A) poderá solicitar esclarecimentos e apontar divergências.</p>
<p>4. A compensação será programada e comunicada com antecedência razoável, respeitando limites diários, intervalos, descanso entre jornadas, descanso semanal e escala 5x2. Não haverá trabalho além dos limites legais.</p>
<p>5. O saldo positivo não compensado no prazo será pago como hora extraordinária, com adicional legal ou normativo. Na rescisão, as horas não compensadas serão pagas conforme art. 59, § 3º, da CLT e normas aplicáveis. Saldo negativo não será descontado automaticamente.</p>
<p>6. Este acordo não autoriza supressão de intervalo, trabalho em descanso sem tratamento legal, alteração unilateral lesiva ou ausência de controle de ponto.</p>
<p class=""local"">{cidadeAss}, {D(p.DataAdmissao)}.</p>", true));

        // ---------------- ANEXO III – CIÊNCIA DAS POLÍTICAS (só as entregues) ----------------
        var entregues = (p.PoliticasEntregues ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries).Where(Politicas.Contains).ToList();
        if (entregues.Count > 0)
            docs.Add(new("anexo3", "Anexo III – Ciência das rotinas e políticas", $@"{cab}<h2>ANEXO III – TERMO DE CIÊNCIA DAS ROTINAS E POLÍTICAS INTERNAS</h2>
<p>Empregado(a): {nome} | CPF: {Cpf(p.Cpf)} | Unidade: {E(loja?.Nome)}</p>
<p>Declaro que recebi ou tive acesso, em versão identificada e datada, às políticas abaixo. A ciência não representa renúncia de direitos nem substitui treinamento efetivo.</p>
<ul class=""chk"">{string.Concat(entregues.Select(x => $"<li>☑ {E(x)}</li>"))}</ul>", true));

        // ---------------- ANEXO V – RISCOS PSICOSSOCIAIS ----------------
        var canal = $"{repr}{(string.IsNullOrWhiteSpace(emp.Telefone) ? "" : " – telefone " + E(emp.Telefone))}{(string.IsNullOrWhiteSpace(emp.Email) ? "" : " – e-mail " + E(emp.Email))}";
        docs.Add(new("anexo5", "Anexo V – Prevenção dos riscos psicossociais", $@"{cab}<h2>ANEXO V – CIÊNCIA E PROCEDIMENTO DE PREVENÇÃO DOS RISCOS PSICOSSOCIAIS</h2>
<p>Este anexo integra as orientações internas de segurança e saúde no trabalho. Não substitui o GRO/PGR, a Avaliação Ergonômica Preliminar (AEP), a atuação de profissional tecnicamente competente, nem as medidas concretas exigidas pela NR-1 e NR-17.</p>
<h3>1. Objetivo</h3>
<p>Prevenir riscos psicossociais relacionados ao trabalho, promovendo organização saudável das atividades, relações respeitosas, comunicação adequada, prevenção de assédio e violência e condições compatíveis com a saúde e a segurança.</p>
<h3>2. Fatores a observar na rotina da EcoGranel</h3>
<ul><li>Sobrecarga de tarefas, falta de pessoal ou distribuição inadequada de atividades.</li><li>Ritmo de trabalho excessivo, pausas insuficientes ou escala que prejudique o descanso.</li><li>Metas ou cobranças incompatíveis com os recursos, o tempo ou a segurança da atividade.</li><li>Falta de clareza sobre funções, prioridades, responsabilidades e orientações.</li><li>Falta de apoio da liderança, comunicação inadequada ou conflitos persistentes na equipe.</li><li>Assédio moral ou sexual, discriminação, humilhação, ameaças, violência ou retaliação.</li><li>Exposição frequente a agressividade de clientes sem orientação, apoio ou procedimento de proteção.</li><li>Mudanças organizacionais sem comunicação ou treinamento suficientes.</li></ul>
<h3>3. Compromissos da empresa</h3>
<ul><li>Realizar AEP contemplando fatores psicossociais, integrada ao GRO, com metodologia adequada à realidade da empresa.</li><li>Ouvir trabalhadores e representantes, quando existentes, e considerar informações de diferentes funções, turnos e unidades.</li><li>Registrar perigos, avaliação dos riscos e medidas no inventário de riscos e plano de ação do PGR, quando exigível, ou na documentação aplicável à empresa.</li><li>Definir responsáveis, prazos e indicadores para acompanhar a execução e a eficácia das medidas preventivas.</li><li>Disponibilizar canal de comunicação acessível e confidencial para relatos de risco, assédio, violência ou sobrecarga.</li><li>Investigar relatos com imparcialidade, proteger a confidencialidade e vedar retaliação contra quem comunica de boa-fé.</li><li>Reavaliar riscos diante de mudanças de equipe, jornada, metas, processos, instalações, ocorrência de incidentes ou sinais de ineficácia das medidas.</li></ul>
<h3>4. Orientações aos empregados</h3>
<ul><li>Tratar colegas, clientes e fornecedores com respeito, sem assédio, discriminação ou violência.</li><li>Comunicar sobrecarga persistente, falta de recursos, conflitos graves ou situações inseguras.</li><li>Participar das consultas e orientações de prevenção, sem obrigação de revelar diagnóstico médico ou informação íntima não necessária.</li><li>Utilizar os canais internos indicados e colaborar com a apuração de fatos, respeitando a privacidade de todos.</li></ul>
<h3>5. Canal de comunicação e encaminhamento</h3>
<p>Canal/responsável designado pela empresa: {canal}. Forma alternativa de comunicação: pessoalmente, na unidade, com a gestão. Prazo interno de confirmação de recebimento: até 2 (dois) dias úteis. Os prazos internos não limitam o direito de buscar autoridades ou serviços de emergência quando necessário.</p>
<h3>6. Ciência</h3>
<p>Declaro que recebi orientação sobre os fatores de risco psicossociais relacionados ao trabalho, os canais de comunicação e o compromisso de prevenção da empresa. Esta ciência não representa declaração de que os riscos estejam eliminados, nem renúncia a direitos.</p>
<p>Unidade: {E(loja?.Nome)} — Empregado(a): {nome}</p>", true));

        // ---------------- IMPRESSOS ----------------
        var linhas = string.Concat(Enumerable.Range(0, 8).Select(_ => "<tr><td></td><td></td><td></td><td></td><td></td></tr>"));
        docs.Add(new("anexo2", "Anexo II – Recibo de uniformes e EPIs", $@"{cab}<h2>ANEXO II – RECIBO DE ENTREGA DE UNIFORMES, EPIs E MATERIAIS</h2>
<p>Empregado(a): {nome} | CPF: {Cpf(p.Cpf)} | Unidade: {E(loja?.Nome)} | Data: ____/____/______</p>
<table class=""grade""><tr><th>Item</th><th>CA (se EPI)</th><th>Quantidade</th><th>Estado/observação</th><th>Assinatura/entrega</th></tr>{linhas}</table>
<p>Declaro ter recebido os itens acima relacionados e ter sido orientado(a) quanto à finalidade, uso, conservação, higienização, guarda e devolução, quando aplicável. A assinatura não autoriza descontos automáticos, que somente poderão ocorrer nos limites da legislação.</p>
<p class=""ass"">Assinatura do(a) empregado(a): __________________________________ Data: ____/____/______</p>
<p class=""ass"">Responsável pela entrega: ______________________________________</p>", false));

        docs.Add(new("anexo4", "Anexo IV – Regulamento-base de premiação", $@"{cab}<h2>ANEXO IV – REGULAMENTO-BASE DE PREMIAÇÃO POR DESEMPENHO</h2>
<p><b>IMPORTANTE:</b> este anexo é uma estrutura para um programa futuro. Antes de pagar prêmios, a empresa deverá completar os critérios, demonstrar desempenho superior ao ordinariamente esperado e validar a prática com o jurídico/contabilidade.</p>
<p>1. Finalidade. Reconhecer resultados extraordinários, individuais ou coletivos, além do desempenho normalmente esperado para as funções.</p>
<p>2. Período de apuração. ____________________________________________ (sem retroatividade).</p>
<p>3. Indicadores e metas. ____________________________________________. Não utilizar critérios discriminatórios nem metas que incentivem violação de normas sanitárias, segurança, atendimento ético ou direitos de clientes.</p>
<p>4. Evidências. A empresa manterá relatórios, registros de apuração, critérios, justificativa de elegibilidade e comprovantes de pagamento.</p>
<p>5. Natureza jurídica. O tratamento como prêmio não salarial depende do atendimento efetivo ao art. 457, §§ 2º e 4º, da CLT. A classificação contábil ou o título do pagamento não altera sua natureza jurídica.</p>
<p>6. Alteração e encerramento. Alterações serão comunicadas para ciclos futuros, respeitando valores já adquiridos e direitos legais. O programa não substitui salário, comissão, adicional, reajuste ou obrigação coletiva.</p>
<p class=""ass"">Responsável pelo programa: ______________________ Data/versão: ______________</p>
<p class=""ass"">Ciência do empregado(a) {nome}: ________________________ Data: ____________________</p>", false));

        return docs;
    }

    /// <summary>Texto que a candidata aceita (todos os documentos digitais, na ordem) e o hash dele.</summary>
    public static (string texto, string hash) Pacote(List<Doc> docs)
    {
        var texto = string.Join("\n<hr class=\"quebra\">\n", docs.Where(x => x.Digital).Select(x => x.Html));
        return (texto, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(texto))));
    }

    public const string Css = @"body{font-family:Georgia,'Times New Roman',serif;font-size:13px;line-height:1.5;color:#111;max-width:780px;margin:24px auto;padding:0 20px}
h2{text-align:center;font-size:16px;margin:8px 0}h3{font-size:13px;margin:16px 0 6px}.empresa{text-align:center;font-weight:bold;letter-spacing:.03em}
.sub{text-align:center;color:#444}p{text-align:justify;margin:6px 0}.falta{background:#fff3cd;color:#8a5a00;padding:0 3px}.local{margin-top:18px}
.grade{width:100%;border-collapse:collapse;margin:10px 0}.grade td,.grade th{border:1px solid #555;padding:10px 6px;font-size:12px}.ass{margin-top:22px}
.chk{list-style:none;padding-left:4px}hr.quebra{page-break-after:always;border:0;margin:28px 0;border-top:1px dashed #bbb}
.carimbo{border:1px solid #2e7d32;background:#f1f8f1;padding:10px;margin-top:20px;font-family:Arial,sans-serif;font-size:12px}
@media print{body{margin:0}hr.quebra{border:0;margin:0}}";

    public static string Pagina(string titulo, string corpo) =>
        $"<!doctype html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>{E(titulo)}</title><style>{Css}</style></head><body>{corpo}</body></html>";

    // ---------------- números por extenso ----------------
    private static readonly string[] Un = ["zero", "um", "dois", "três", "quatro", "cinco", "seis", "sete", "oito", "nove", "dez", "onze", "doze", "treze", "quatorze", "quinze", "dezesseis", "dezessete", "dezoito", "dezenove"];
    private static readonly string[] Dz = ["", "", "vinte", "trinta", "quarenta", "cinquenta", "sessenta", "setenta", "oitenta", "noventa"];
    private static readonly string[] Ct = ["", "cento", "duzentos", "trezentos", "quatrocentos", "quinhentos", "seiscentos", "setecentos", "oitocentos", "novecentos"];

    private static string Ate999(int n)
    {
        if (n == 100) return "cem";
        if (n < 20) return Un[n];
        var partes = new List<string>();
        if (n >= 100) { partes.Add(Ct[n / 100]); n %= 100; }
        if (n >= 20) { partes.Add(Dz[n / 10]); n %= 10; if (n > 0) partes.Add(Un[n]); }
        else if (n > 0) partes.Add(Un[n]);
        return string.Join(" e ", partes);
    }

    public static string Extenso(long n)
    {
        if (n < 1000) return Ate999((int)n);
        var mil = n / 1000; var resto = n % 1000;
        var s = mil == 1 ? "mil" : Ate999((int)mil) + " mil";
        if (resto == 0) return s;
        return s + (resto < 100 || resto % 100 == 0 ? " e " : " ") + Ate999((int)resto);
    }

    public static string ExtensoReais(decimal v)
    {
        var reais = (long)Math.Floor(v); var cent = (int)Math.Round((v - reais) * 100);
        var s = reais == 0 ? "" : Extenso(reais) + (reais == 1 ? " real" : " reais");
        if (cent > 0) s += (s.Length > 0 ? " e " : "") + Extenso(cent) + (cent == 1 ? " centavo" : " centavos");
        return s;
    }
}
