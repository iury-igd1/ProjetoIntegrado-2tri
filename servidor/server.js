// Módulo: Servidor Web / API REST (DAPL)
// Recebe as leituras enviadas pelo C#, encaminha para a IA e retorna ao frontend

const express = require('express') // Framework principal para criar o servidor HTTP e as rotas da API
const path = require('path') // Lida com caminhos de arquivos
const { exec } = require('child_process') // Permite executar comandos externos
const util = require('util') // Utilitários internos do Node.js
const fs = require('fs') // Permite ler e escrever arquivos

const execPromise = util.promisify(exec) // Transforma o 'exec' em uma Promise moderna (async/await)

const app = express() // Cria a aplicação Express, que vai concentrar todas as rotas HTTP do servidor
app.use(express.json()) // Interpreta automaticamente o corpo das requisições com Content-Type "application/json" e forma req.body

let historico = [] // Array com todas as leituras recebidas nesta execução do servidor
let proximoId = 1 // Contador usado como identificador de cada leitura registrada
const HISTORICO_MAX = 100 // Limite máximo de leituras mantidas em memória

// Rota raiz: serve a página HTML do dashboard quando o navegador acessa http://localhost:8000/
app.get('/', (req, res) => {
  // Lê o arquivo index.html
  fs.readFile('index.html', (err, data) => {
    if (err) {
      // Se o arquivo não puder ser lido, registra o erro no console
      console.error('Erro ao carregar a página HTML:', err)
      // Responde ao navegador com erro 500
      return res.status(500).send('<h1>Erro 500</h1><p>Falha interna do servidor ao carregar a página.</p>')
    }

    res.setHeader('Content-Type', 'text/html; charset=utf-8') // Garante que o navegador interprete a resposta como HTML
    // Envia o conteúdo do arquivo lido para o navegador
    res.send(data)
  })
})

// Gera a data e hora atual do servidor no formato AAAA-MM-DD HH:MM:SS
function formatarDataAtual() {
  const data = new Date() // Captura o instante atual do sistema
  return (
    data.getFullYear() +
    '-' +
    String(data.getMonth() + 1).padStart(2, '0') + // Mês
    '-' +
    String(data.getDate()).padStart(2, '0') + // Dia do mês
    ' ' +
    String(data.getHours()).padStart(2, '0') + // Hora
    ':' +
    String(data.getMinutes()).padStart(2, '0') + // Minuto
    ':' +
    String(data.getSeconds()).padStart(2, '0') // Segundo
  )
}

// Inicia o Python da classificação, envia a umidade, pega a classe que a IA adivinhou e fecha o Python
async function classificarComPython(valor) {
  try {
    // Roda o comando 'python ia_script.py {valor}'
    const { stdout } = await execPromise(`python ia_script.py ${valor}`)
    // Remove espaços em branco/quebras de linha que o print() do Python adiciona automaticamente ao final da saída
    return stdout.trim()
  } catch (erro) {
    // Se o Python não estiver instalado, o script falhar, ou o modelo não existir, registra o erro
    console.error('Erro ao rodar o script Python: ', erro)
    return 'Erro de Classificação'
  }
}

// Rota principal da API: recebe uma leitura enviada pelo C#, valida, classifica com a IA e armazena o resultado no histórico
app.post('/api/leitura', async (req, res) => {
  const valor = req.body.valor // Valor percentual da leitura enviado pelo C# no corpo JSON
  const filtro_ativo = req.body.filtro_ativo || false // Indica se o filtro está ativo

  // Verifica se o campo foi realmente enviado no corpo da requisição
  if (valor === undefined) {
    return res.status(422).json({ erro: 'Campo "valor" não informado' })
  }

  // Verifica se o valor é de fato um número finito (rejeita strings, texto etc.)
  if (typeof valor !== 'number' || !Number.isFinite(valor)) {
    return res.status(422).json({ erro: 'O valor deve ser um número válido' })
  }

  // Verifica se o número está dentro da faixa esperada (0% a 100%)
  if (valor < 0 || valor > 100) {
    return res.status(422).json({ erro: 'Valor fora da faixa esperada (0-100%)' })
  }

  const classificacao = await classificarComPython(valor) // Chama o módulo de IA e aguarda a classe retornada

  // Monta o objeto que representa esta leitura
  const novoRegistro = {
    id: proximoId, // Identificador sequencial único da leitura
    valor: Number(valor.toFixed(2)), // Valor arredondado para 2 casas decimais
    filtro_ativo: filtro_ativo, // Se o filtro está ativo
    classificacao: classificacao, // Classe retornada pela IA
    timestamp: formatarDataAtual(), // Data/hora em que o servidor processou a leitura
  }

  historico.push(novoRegistro) // Adiciona o novo registro ao final do histórico
  proximoId++ // Incrementa o contador para a próxima leitura ter um ID diferente
  if (historico.length > HISTORICO_MAX) {
    // Se o histórico ultrapassar o limite máximo definido, remove o registro mais antigo (posição 0)
    historico.shift()
  }
  res.json(novoRegistro) // Devolve o registro completo (incluindo a classificação) para o C#
})

// Devolve as últimas N leituras do histórico, usadas pelo frontend para montar a tabela e o gráfico de evolução
app.get('/api/historico', (req, res) => {
  // Lê o parâmetro de query "?limite=N" (ex.: /api/historico?limite=30); usa 30 como padrão se não informado ou inválido
  const limite = parseInt(req.query.limite) || 30
  res.json(historico.slice(-limite)) // Retorna apenas os últimos "limite" itens do array
})

// Devolve somente a leitura mais recente, usada para atualizar o painel principal (valor atual + classificação)
app.get('/api/atual', (req, res) => {
  if (historico.length === 0) {
    // Ainda não chegou nenhuma leitura desde que o servidor foi iniciado
    return res.json({ mensagem: 'Nenhuma leitura recebida ainda' })
  }
  res.json(historico[historico.length - 1]) // Retorna o último elemento do array
})

// Calcula estatísticas simples sobre todo o histórico e sinaliza se a última leitura está em um estado considerado crítico
app.get('/api/estatisticas', (req, res) => {
  if (historico.length === 0) {
    // Sem dados ainda: devolve uma resposta "vazia"
    return res.json({
      media: null,
      maximo: null,
      minimo: null,
      total_leituras: 0,
      alerta_critico: false,
    })
  }

  const valores = historico.map((item) => item.valor) // Extrai apenas os valores numéricos de todas as leituras armazenadas
  const media = valores.reduce((a, b) => a + b, 0) / valores.length // Soma todos os valores e divide pela quantidade (média)
  const maximo = Math.max(...valores) // Maior valor já registrado no histórico
  const minimo = Math.min(...valores) // Menor valor já registrado no histórico

  // Verifica se a classificação da leitura MAIS RECENTE corresponde a um dos estados considerados críticos
  const ultima_class = historico[historico.length - 1].classificacao
  const alerta = ultima_class === 'Seco' || ultima_class === 'Encharcado'

  res.json({
    media: Number(media.toFixed(2)), // Média arredondada para 2 casas decimais
    maximo: Number(maximo.toFixed(2)), // Máximo arredondado para 2 casas decimais
    minimo: Number(minimo.toFixed(2)), // Mínimo arredondado para 2 casas decimais
    total_leituras: valores.length, // Quantidade total de leituras consideradas no cálculo
    alerta_critico: alerta, // Booleano usado pelo frontend para exibir (ou não) o banner de alerta
  })
})

// Limpa todo o histórico, permitindo reiniciar a demonstração do zero sem reiniciar o servidor
app.delete('/api/historico', (req, res) => {
  historico = []
  res.json({ mensagem: 'Histórico limpo' })
})

// Inicia o servidor HTTP na porta 8000, o mesmo endpoint configurado por padrão no C#
app.listen(8000, () => {
  console.log('Servidor Principal (Node.js) rodando em http://localhost:8000')
})
