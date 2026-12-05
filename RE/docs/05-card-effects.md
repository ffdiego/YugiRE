# Efeitos das cartas — questão em aberto

## Parametrização de Rituais

[Tabela de Rituais](../../docs/cards/ritual-bindings.md): as 16 cartas P269 compartilham
callbacks e consultam palavras uint32 que codificam magia, monstro e requisito
de nível. Black Luster Ritual seleciona Black Luster Soldier e nível 8.
A tabela foi catalogada; seleção, pagamento e colocação não estão fechados.

## Limpeza de equipamentos

[Continuação](../../docs/cards/equipment-cleanup.md): a retirada de campo limpa referências
por coordenada e compacta os arrays de posições/metadados. Ao sair o monstro
pelo caminho de destruição, associações tipo 1 encaminham também a retirada
dos equipamentos. O contador define o prefixo ativo; bytes antigos no fim
da lista não são zerados pelo compactador.

## Equipamento e recálculo de atributos

[Legendary Sword](../../docs/cards/legendary-sword.md) liga o callback compartilhado ao
comando 0xB2, que acrescenta associação tipo 1 no monstro. 0x0056DD30 percorre
essa associação e chama 0x0056FD40 para a contribuição por ID: Warrior recebe
300 ATK/300 DEF no caminho comum. Seleção e cálculo conferem o tipo dinâmico.
A limpeza comum foi seguida acima; composição completa de modificadores e
demais rotas de movimento continuam abertas.

## Inventário estrutural completo da tabela

O [catálogo de callbacks](17-card-callback-catalog.md) agrupa 443 registros
em 269 combinações exatas, com 219 endereços principais distintos. Ele orienta
estudos por famílias; igualdade de ponteiros não prova igualdade de regras.
Inclui registros nulos, nomes vazios e um ID sem mapeamento, sem atribuir
ausência de efeito a essas condições. Legendary Sword foi seguida no estudo acima.

## Supressão FLIP por Royal Command

[Royal Command](../../docs/cards/royal-command.md), ID 0x5FA, participa de verificações
genéricas e tem ramo próprio em um callback compartilhado. Pode marcar outro
pedido com OR 0x0E, e a máquina de resolução pode desviar antes de chamar o
callback do monstro FLIP. Flags globais e por posição usam máscara 0x20;
as relações entre esses campos foram seguidas sem assumir equivalência geral.

## Classificação FLIP e mudança de face

[Continuação de Man-Eater Bug](../../docs/cards/man-eater-flip-activation.md):
0x00567620 reconhece IDs 500 e 762 no executável. 0x00574F70 pode emitir
0x80 e criar pedido por 0x005BA490 após validar condições genéricas.
O consumidor alterna a máscara 0x0002 em registro+6. Produtor condicional comprovado;
entradas por interface/batalha e timing completos continuam pendentes.

## Descarte como etapa de preparação

[Tribute e callback compartilhado](../../docs/cards/tribute-discard-cost.md) separam
disponibilidade (+12), preparação do descarte (+16), alvo (+20) e resolução
(+4). O descarte usa descritor tipo 2 e comando 0x8E, com compactação da mão.
Quantidades 1/2/5 são selecionadas por ID no mesmo callback. A condição
0x00583510 da resolução trata de Big Shield Gardna; não cobra o descarte.

## Destruição por efeito até a escrita de estado

A [continuação de Man-Eater Bug](../../docs/cards/monster-destruction.md) liga
0x00576960/0x00576B30 ao comando 0x79 e seu consumidor 0x00404B40.
A origem de campo é zerada e a palavra da carta é inserida na região 14;
o desvio de Banisher seleciona a 15. As quatro fichas de ID 0x780–0x783
não são inseridas nessas listas. Dependências têm preparação e emissão
recursivas separadas; regras completas de proteção e ordem de eventos pendentes.

## Seleção e revalidação de alvo

[Man-Eater Bug](../../docs/cards/man-eater-bug-targeting.md) usa o slot +8 para filtrar
candidatos e compartilha resolução/+20 com Tribute to The Doomed. O alvo em
pedido+6 contém lado, posição e chave de oito bits. 0x00583470 confere contador,
ocupação e chave na posição antes de a resolução emitir a operação por máscara.
O custo de Tribute foi seguido no estudo acima; a matriz completa de
interações continua aberta.

## Comparação estática: Sparks e Ookazi

[Duas cartas de dano simples](../../docs/cards/sparks-ookazi.md) compartilham os callbacks
0x00584E60 e 0x00593CC0. A seleção por ID dentro do callback escolhe 200/800,
depois usa o mesmo emissor 0x005784E0 identificado para Parasite.
Isso confirma uma combinação de tabela de callbacks, código compartilhado e
condições por ID. Não há evidência de uma função exclusiva por carta nesses casos.

## Caso funcional concluído: Parasite Paracide

Ver [análise consolidada](../../docs/cards/parasite-paracide.md). O caso liga callbacks
por ID, pedidos de 20 bytes, comandos de oito bytes e modificadores dinâmicos.
Foram seguidos embaralhamento, colocação, -1000 LP e classe Insect. É uma
conclusão específica de análise estática; a arquitetura de todos os efeitos
continua aberta. As observações cronológicas abaixo são histórico.

Décima primeira rodada: [pedido de 20 bytes e transporte da chave](14-parasite-request-key.md)
confirmados. A emissão com 0x365F preserva a chave de uma palavra de estado,
mas seleciona outro ramo do callback de Parasite Paracide. Criação e limpeza
não foram demonstradas como consequências da mesma chamada.

Décima rodada: [registro por ID e callback de Parasite Paracide](13-parasite-creation.md)
confirmados. A busca 0x0059DBE0 converte índice→ID e localiza registro de
24 bytes; 0x0059DEB0 chama o ponteiro em +4. Para ID 762, chega a 0x005875A0,
cujo ramo examinado cria associação de tipo 13. Há evidência de callbacks
selecionados por carta nesse caminho; não foi provada arquitetura exclusiva
para todos os efeitos nem reconstruído o comportamento completo dessa carta.

Oitava rodada: o caminho de Parasite Paracide chega a uma limpeza concreta
da associação via comando 0x4D. [Produtor, fila, dispatcher e duas escritas](11-command-4d.md).
A existência desse dispatcher de comandos não resolve a arquitetura geral
de efeitos. Criação da associação com nibble 13 e significado do vínculo
continuam em aberto. As rodadas abaixo registram o progresso anterior.

Nenhuma evidência suficiente nesta rodada para distinguir funções por carta, tabelas, IDs de comportamento, bytecode ou combinação. Arquivos `.txt` citados em strings não comprovam scripts de efeitos.

Plano futuro: estabelecer IDs com uma tabela verificável; seguir os consumidores; comparar duas cartas com comportamentos distintos; localizar dispatch por ID, tabelas de ponteiros ou loop de interpretação. Registrar também evidência contrária a cada hipótese. Nenhum endereço de efeito foi atribuído.

Quarta rodada: CARD_Prop.bin é tabela de propriedades compactadas, incluindo ATK/DEF; não há evidência de bytecode de efeitos nela. O discriminante de classe e campos que se sobrepõem conforme a classe não bastam para inferir um identificador de efeito. As funções 0x004025D0/0x00402700/0x00402740 são acessores de propriedades, não resolvedores de efeito comprovados. Próxima trilha: confirmar correspondência de IDs antes de seguir os chamadores das regras.

Quinta rodada: conversão entre IDs e índices validada nas tabelas. 0x00570BE0 e 0x00570C70 usam IDs constantes 0x2FA e 0x443, convertendo-os e comparando índices em registros globais. É evidência de condições dependentes de IDs escritas no código, mas não identifica efeito, tipo de decisão ou arquitetura geral de resolução. Evitar concluir prematuramente que há uma função por carta. [Evidência](evidence/card-id-instructions.txt).

Sexta rodada: a tabela inglesa associa esses IDs a **Parasite Paracide** e **Graverobber**, respectivamente. [Relatório de nomes](evidence/deck-name-validation.json). Próxima investigação pode seguir callers de apenas uma dessas funções para descobrir o significado dos registros comparados e a relação com regras. Nomes iguais nos pares ID/ID+2000 observados não provam que o +2000 represente estado de efeito; essa hipótese continua aberta.
