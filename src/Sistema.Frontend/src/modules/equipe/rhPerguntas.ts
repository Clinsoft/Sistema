// Perguntas dos formulários de RH (notas de 1 a 5). As chaves ficam gravadas nas respostas — não renomear.
export const PERGUNTAS_EXPERIENCIA = [
  { k: 'pontualidade', t: 'Pontualidade e assiduidade' },
  { k: 'atendimento', t: 'Atendimento ao cliente' },
  { k: 'caixa', t: 'Caixa e procedimentos do sistema' },
  { k: 'organizacao', t: 'Organização, limpeza e reposição' },
  { k: 'produtos', t: 'Conhecimento dos produtos' },
  { k: 'equipe', t: 'Trabalho em equipe e postura' },
  { k: 'iniciativa', t: 'Iniciativa e vontade de aprender' },
]

export const PERGUNTAS_SAIDA = [
  { k: 'lideranca', t: 'Relação com a gestão' },
  { k: 'equipe', t: 'Relação com as colegas' },
  { k: 'salario', t: 'Salário e benefícios' },
  { k: 'escala', t: 'Escala e horários' },
  { k: 'treinamento', t: 'Treinamento recebido' },
  { k: 'ambiente', t: 'Ambiente e condições de trabalho' },
]
export const MOTIVOS_SAIDA = ['Pedido: outro emprego', 'Pedido: salário', 'Pedido: horário/escala', 'Pedido: estudo', 'Pedido: mudança de cidade',
  'Pedido: relação com a gestão/equipe', 'Pedido: motivos pessoais/família', 'Dispensa: desempenho', 'Dispensa: conduta', 'Fim da experiência', 'Outro']

/** O que fazer quando a nota da pergunta fica abaixo de 4. */
export const DICAS_CLIMA: Record<string, string> = {
  orgulho: 'reconheça o bom trabalho e conte à equipe os resultados e planos da empresa.',
  lideranca: 'converse com cada pessoa todo mês, ouvindo e dando retorno sobre o trabalho.',
  equipe: 'observe se há conflito ou divisão desigual de tarefas e converse com a equipe.',
  escala: 'entregue a escala com antecedência, evite mudanças de última hora e pergunte o que mais incomoda.',
  salario: 'explique os reajustes e como se ganha o prêmio, inclusive quando ele não é pago.',
  treinamento: 'pergunte em que a equipe tem mais dúvida e marque um treinamento curto.',
  condicoes: 'pergunte o que falta ou atrapalha no dia a dia e resolva primeiro o que é simples.',
  recomendaria: 'veja as outras notas baixas: elas costumam explicar por que a pessoa não recomendaria.',
}

export const PERGUNTAS_CLIMA = [
  { k: 'orgulho', t: 'Sinto orgulho de trabalhar aqui' },
  { k: 'lideranca', t: 'Minha gestora me trata com respeito e me dá retorno' },
  { k: 'equipe', t: 'Tenho uma boa relação com as colegas' },
  { k: 'escala', t: 'A escala e os horários são justos' },
  { k: 'salario', t: 'Meu salário e a premiação são justos pelo que faço' },
  { k: 'treinamento', t: 'Recebi o treinamento que preciso para trabalhar bem' },
  { k: 'condicoes', t: 'Tenho as condições e materiais para fazer meu trabalho' },
  { k: 'recomendaria', t: 'Recomendaria a empresa para uma amiga trabalhar' },
]
