#include "ac_internal.h"
#include <stdlib.h>
#include <string.h>
#include <wctype.h>
#include <stdio.h>

/* ---- Value Representation ---- */
typedef enum {
    VAL_INT   = 0,
    VAL_POINT = 1,
    VAL_STR   = 2
} ValKind;

typedef struct {
    ValKind kind;
    int64_t i;
    int32_t x;
    int32_t y;
    wchar_t str[AC_MAX_KEY_TEXT];
} ScriptVal;

static ScriptVal val_int(int64_t v) {
    ScriptVal r;
    memset(&r, 0, sizeof(r));
    r.kind = VAL_INT;
    r.i = v;
    return r;
}

static ScriptVal val_pt(int32_t x, int32_t y) {
    ScriptVal r;
    memset(&r, 0, sizeof(r));
    r.kind = VAL_POINT;
    r.x = x;
    r.y = y;
    return r;
}

/* ---- Lexer ---- */
typedef enum {
    TOK_EOF = 0,
    TOK_IDENT,
    TOK_NUM,
    TOK_STR,
    TOK_KW_INT,
    TOK_KW_IF,
    TOK_KW_ELSE,
    TOK_KW_WHILE,
    TOK_KW_FOR,
    TOK_KW_BREAK,
    TOK_KW_CONTINUE,
    TOK_LPAREN, TOK_RPAREN,
    TOK_LBRACE, TOK_RBRACE,
    TOK_SEMI, TOK_COMMA, TOK_DOT,
    TOK_ASSIGN, TOK_PLUS_EQ, TOK_MINUS_EQ, TOK_MUL_EQ, TOK_DIV_EQ,
    TOK_PLUS, TOK_MINUS, TOK_MUL, TOK_DIV, TOK_MOD,
    TOK_INC, TOK_DEC,
    TOK_EQ, TOK_NEQ, TOK_LT, TOK_LE, TOK_GT, TOK_GE,
    TOK_AND, TOK_OR, TOK_NOT
} TokKind;

typedef struct {
    TokKind kind;
    int32_t line;
    int32_t col;
    int64_t num_val;
    wchar_t text[AC_MAX_KEY_TEXT];
} Token;

typedef struct {
    const wchar_t* src;
    size_t pos;
    int32_t line;
    int32_t col;
    Token cur;
    int32_t has_err;
    int32_t err_line;
    int32_t err_col;
    wchar_t err_msg[AC_MAX_ERR_TEXT];
} Lexer;

static void lex_error(Lexer* lx, int32_t line, int32_t col, const wchar_t* msg) {
    if (!lx->has_err) {
        lx->has_err = 1;
        lx->err_line = line;
        lx->err_col = col;
        wcsncpy_s(lx->err_msg, AC_MAX_ERR_TEXT, msg, _TRUNCATE);
    }
}

static wchar_t lx_peek(Lexer* lx, size_t offset) {
    size_t p = lx->pos + offset;
    return lx->src[p];
}

static wchar_t lx_adv(Lexer* lx) {
    wchar_t c = lx->src[lx->pos];
    if (c == L'\0') return L'\0';
    lx->pos++;
    if (c == L'\n') {
        lx->line++;
        lx->col = 1;
    } else {
        lx->col++;
    }
    return c;
}

static void lx_skip_ws(Lexer* lx) {
    while (1) {
        wchar_t c = lx_peek(lx, 0);
        if (c == L' ' || c == L'\t' || c == L'\r' || c == L'\n') {
            lx_adv(lx);
        } else if (c == L'/' && lx_peek(lx, 1) == L'/') {
            while (lx_peek(lx, 0) != L'\0' && lx_peek(lx, 0) != L'\n') lx_adv(lx);
        } else if (c == L'/' && lx_peek(lx, 1) == L'*') {
            int32_t sl = lx->line, sc = lx->col;
            lx_adv(lx); lx_adv(lx);
            while (lx_peek(lx, 0) != L'\0') {
                if (lx_peek(lx, 0) == L'*' && lx_peek(lx, 1) == L'/') {
                    lx_adv(lx); lx_adv(lx);
                    break;
                }
                lx_adv(lx);
            }
            if (lx_peek(lx, 0) == L'\0') {
                /* Check if closed cleanly; if not, only error if unclosed */
                if (lx->pos < 2 || lx->src[lx->pos - 2] != L'*' || lx->src[lx->pos - 1] != L'/') {
                    lex_error(lx, sl, sc, L"Unterminated block comment");
                    return;
                }
            }
        } else {
            break;
        }
    }
}

static void lx_next(Lexer* lx) {
    lx_skip_ws(lx);
    Token t;
    memset(&t, 0, sizeof(t));
    t.line = lx->line;
    t.col = lx->col;

    wchar_t c = lx_peek(lx, 0);
    if (c == L'\0') {
        t.kind = TOK_EOF;
        lx->cur = t;
        return;
    }

    if (iswalpha(c) || c == L'_') {
        size_t i = 0;
        while ((iswalnum(lx_peek(lx, 0)) || lx_peek(lx, 0) == L'_') && i < AC_MAX_KEY_TEXT - 1) {
            t.text[i++] = lx_adv(lx);
        }
        while (iswalnum(lx_peek(lx, 0)) || lx_peek(lx, 0) == L'_') lx_adv(lx);
        t.text[i] = L'\0';
        if (wcscmp(t.text, L"int") == 0) t.kind = TOK_KW_INT;
        else if (wcscmp(t.text, L"if") == 0) t.kind = TOK_KW_IF;
        else if (wcscmp(t.text, L"else") == 0) t.kind = TOK_KW_ELSE;
        else if (wcscmp(t.text, L"while") == 0) t.kind = TOK_KW_WHILE;
        else if (wcscmp(t.text, L"for") == 0) t.kind = TOK_KW_FOR;
        else if (wcscmp(t.text, L"break") == 0) t.kind = TOK_KW_BREAK;
        else if (wcscmp(t.text, L"continue") == 0) t.kind = TOK_KW_CONTINUE;
        else t.kind = TOK_IDENT;
        lx->cur = t;
        return;
    }

    if (iswdigit(c)) {
        int64_t v = 0;
        while (iswdigit(lx_peek(lx, 0))) {
            v = v * 10 + (lx_adv(lx) - L'0');
        }
        t.kind = TOK_NUM;
        t.num_val = v;
        lx->cur = t;
        return;
    }

    if (c == L'"') {
        lx_adv(lx);
        size_t i = 0;
        while (lx_peek(lx, 0) != L'\0' && lx_peek(lx, 0) != L'"' && lx_peek(lx, 0) != L'\n') {
            wchar_t ch = lx_adv(lx);
            if (ch == L'\\' && lx_peek(lx, 0) != L'\0') {
                ch = lx_adv(lx);
            }
            if (i < AC_MAX_KEY_TEXT - 1) t.text[i++] = ch;
        }
        if (lx_peek(lx, 0) != L'"') {
            lex_error(lx, t.line, t.col, L"Unterminated string literal");
            t.kind = TOK_EOF;
        } else {
            lx_adv(lx);
            t.kind = TOK_STR;
        }
        t.text[i] = L'\0';
        lx->cur = t;
        return;
    }

    lx_adv(lx);
    wchar_t n = lx_peek(lx, 0);
    switch (c) {
        case L'(': t.kind = TOK_LPAREN; break;
        case L')': t.kind = TOK_RPAREN; break;
        case L'{': t.kind = TOK_LBRACE; break;
        case L'}': t.kind = TOK_RBRACE; break;
        case L';': t.kind = TOK_SEMI; break;
        case L',': t.kind = TOK_COMMA; break;
        case L'.': t.kind = TOK_DOT; break;
        case L'%': t.kind = TOK_MOD; break;
        case L'+':
            if (n == L'+') { lx_adv(lx); t.kind = TOK_INC; }
            else if (n == L'=') { lx_adv(lx); t.kind = TOK_PLUS_EQ; }
            else t.kind = TOK_PLUS;
            break;
        case L'-':
            if (n == L'-') { lx_adv(lx); t.kind = TOK_DEC; }
            else if (n == L'=') { lx_adv(lx); t.kind = TOK_MINUS_EQ; }
            else t.kind = TOK_MINUS;
            break;
        case L'*':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_MUL_EQ; }
            else t.kind = TOK_MUL;
            break;
        case L'/':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_DIV_EQ; }
            else t.kind = TOK_DIV;
            break;
        case L'=':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_EQ; }
            else t.kind = TOK_ASSIGN;
            break;
        case L'!':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_NEQ; }
            else t.kind = TOK_NOT;
            break;
        case L'<':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_LE; }
            else t.kind = TOK_LT;
            break;
        case L'>':
            if (n == L'=') { lx_adv(lx); t.kind = TOK_GE; }
            else t.kind = TOK_GT;
            break;
        case L'&':
            if (n == L'&') { lx_adv(lx); t.kind = TOK_AND; }
            else { lex_error(lx, t.line, t.col, L"Unexpected '&' (use '&&')"); t.kind = TOK_EOF; }
            break;
        case L'|':
            if (n == L'|') { lx_adv(lx); t.kind = TOK_OR; }
            else { lex_error(lx, t.line, t.col, L"Unexpected '|' (use '||')"); t.kind = TOK_EOF; }
            break;
        default:
            lex_error(lx, t.line, t.col, L"Unexpected character");
            t.kind = TOK_EOF;
            break;
    }
    lx->cur = t;
}

/* ---- AST ---- */
typedef enum {
    AST_NUM = 1, AST_STR, AST_VAR, AST_UNARY, AST_POSTFIX, AST_BINOP,
    AST_ASSIGN, AST_CALL, AST_MEMBER,
    AST_BLOCK, AST_DECL, AST_EXPR_STMT, AST_IF, AST_WHILE, AST_FOR,
    AST_BREAK, AST_CONTINUE
} AstKind;

typedef struct AstNode AstNode;
struct AstNode {
    AstKind  kind;
    int32_t  line;
    TokKind  op;
    int64_t  num_val;
    wchar_t  name[AC_MAX_KEY_TEXT];
    AstNode* left;
    AstNode* right;
    AstNode* cond;
    AstNode* step;
    AstNode** list;
    int32_t  list_len;
    int32_t  list_cap;
};

static AstNode* ast_new(AstKind kind, int32_t line) {
    AstNode* n = (AstNode*)calloc(1, sizeof(AstNode));
    if (n) {
        n->kind = kind;
        n->line = line;
    }
    return n;
}

static void ast_push(AstNode* parent, AstNode* child) {
    if (!parent || !child) return;
    if (parent->list_len >= parent->list_cap) {
        int32_t ncap = parent->list_cap == 0 ? 8 : parent->list_cap * 2;
        AstNode** nl = (AstNode**)realloc(parent->list, (size_t)ncap * sizeof(AstNode*));
        if (!nl) return;
        parent->list = nl;
        parent->list_cap = ncap;
    }
    parent->list[parent->list_len++] = child;
}

static void ast_free(AstNode* n) {
    if (!n) return;
    ast_free(n->left);
    ast_free(n->right);
    ast_free(n->cond);
    ast_free(n->step);
    for (int32_t i = 0; i < n->list_len; i++) {
        ast_free(n->list[i]);
    }
    free(n->list);
    free(n);
}

/* ---- Recursive Descent Parser ---- */
typedef struct {
    Lexer* lx;
} Parser;

static AstNode* parse_stmt(Parser* ps);
static AstNode* parse_expr(Parser* ps);

static int expect(Parser* ps, TokKind k, const wchar_t* msg) {
    if (ps->lx->has_err) return 0;
    if (ps->lx->cur.kind != k) {
        lex_error(ps->lx, ps->lx->cur.line, ps->lx->cur.col, msg);
        return 0;
    }
    lx_next(ps->lx);
    return 1;
}

static AstNode* parse_primary(Parser* ps) {
    Lexer* lx = ps->lx;
    if (lx->has_err) return NULL;
    Token t = lx->cur;

    if (t.kind == TOK_NUM) {
        lx_next(lx);
        AstNode* n = ast_new(AST_NUM, t.line);
        n->num_val = t.num_val;
        return n;
    }
    if (t.kind == TOK_STR) {
        lx_next(lx);
        AstNode* n = ast_new(AST_STR, t.line);
        wcsncpy_s(n->name, AC_MAX_KEY_TEXT, t.text, _TRUNCATE);
        return n;
    }
    if (t.kind == TOK_IDENT) {
        lx_next(lx);
        if (lx->cur.kind == TOK_LPAREN) {
            lx_next(lx);
            AstNode* call = ast_new(AST_CALL, t.line);
            wcsncpy_s(call->name, AC_MAX_KEY_TEXT, t.text, _TRUNCATE);
            if (lx->cur.kind != TOK_RPAREN) {
                while (1) {
                    AstNode* arg = parse_expr(ps);
                    if (!arg) { ast_free(call); return NULL; }
                    ast_push(call, arg);
                    if (lx->cur.kind == TOK_COMMA) {
                        lx_next(lx);
                    } else {
                        break;
                    }
                }
            }
            if (!expect(ps, TOK_RPAREN, L"Expected ')' after function arguments")) {
                ast_free(call);
                return NULL;
            }
            return call;
        }
        AstNode* v = ast_new(AST_VAR, t.line);
        wcsncpy_s(v->name, AC_MAX_KEY_TEXT, t.text, _TRUNCATE);
        return v;
    }
    if (t.kind == TOK_LPAREN) {
        lx_next(lx);
        AstNode* e = parse_expr(ps);
        if (!expect(ps, TOK_RPAREN, L"Expected ')'")) {
            ast_free(e);
            return NULL;
        }
        return e;
    }

    lex_error(lx, t.line, t.col, L"Expected expression");
    return NULL;
}

static AstNode* parse_postfix(Parser* ps) {
    AstNode* n = parse_primary(ps);
    if (!n) return NULL;
    while (!ps->lx->has_err) {
        if (ps->lx->cur.kind == TOK_DOT) {
            lx_next(ps->lx);
            if (ps->lx->cur.kind != TOK_IDENT) {
                lex_error(ps->lx, ps->lx->cur.line, ps->lx->cur.col, L"Expected property name after '.'");
                ast_free(n);
                return NULL;
            }
            AstNode* m = ast_new(AST_MEMBER, ps->lx->cur.line);
            wcsncpy_s(m->name, AC_MAX_KEY_TEXT, ps->lx->cur.text, _TRUNCATE);
            m->left = n;
            lx_next(ps->lx);
            n = m;
        } else if (ps->lx->cur.kind == TOK_INC || ps->lx->cur.kind == TOK_DEC) {
            TokKind op = ps->lx->cur.kind;
            int32_t ln = ps->lx->cur.line;
            lx_next(ps->lx);
            AstNode* p = ast_new(AST_POSTFIX, ln);
            p->op = op;
            p->left = n;
            n = p;
        } else {
            break;
        }
    }
    return n;
}

static AstNode* parse_unary(Parser* ps) {
    TokKind k = ps->lx->cur.kind;
    if (k == TOK_PLUS || k == TOK_MINUS || k == TOK_NOT || k == TOK_INC || k == TOK_DEC) {
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_unary(ps);
        if (!r) return NULL;
        AstNode* u = ast_new(AST_UNARY, ln);
        u->op = k;
        u->left = r;
        return u;
    }
    return parse_postfix(ps);
}

static AstNode* parse_mul(Parser* ps) {
    AstNode* l = parse_unary(ps);
    while (l && !ps->lx->has_err &&
           (ps->lx->cur.kind == TOK_MUL || ps->lx->cur.kind == TOK_DIV || ps->lx->cur.kind == TOK_MOD)) {
        TokKind op = ps->lx->cur.kind;
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_unary(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = op; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_add(Parser* ps) {
    AstNode* l = parse_mul(ps);
    while (l && !ps->lx->has_err &&
           (ps->lx->cur.kind == TOK_PLUS || ps->lx->cur.kind == TOK_MINUS)) {
        TokKind op = ps->lx->cur.kind;
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_mul(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = op; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_rel(Parser* ps) {
    AstNode* l = parse_add(ps);
    while (l && !ps->lx->has_err &&
           (ps->lx->cur.kind == TOK_LT || ps->lx->cur.kind == TOK_LE ||
            ps->lx->cur.kind == TOK_GT || ps->lx->cur.kind == TOK_GE)) {
        TokKind op = ps->lx->cur.kind;
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_add(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = op; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_eq(Parser* ps) {
    AstNode* l = parse_rel(ps);
    while (l && !ps->lx->has_err &&
           (ps->lx->cur.kind == TOK_EQ || ps->lx->cur.kind == TOK_NEQ)) {
        TokKind op = ps->lx->cur.kind;
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_rel(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = op; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_and(Parser* ps) {
    AstNode* l = parse_eq(ps);
    while (l && !ps->lx->has_err && ps->lx->cur.kind == TOK_AND) {
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_eq(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = TOK_AND; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_or(Parser* ps) {
    AstNode* l = parse_and(ps);
    while (l && !ps->lx->has_err && ps->lx->cur.kind == TOK_OR) {
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_and(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* b = ast_new(AST_BINOP, ln);
        b->op = TOK_OR; b->left = l; b->right = r;
        l = b;
    }
    return l;
}

static AstNode* parse_expr(Parser* ps) {
    AstNode* l = parse_or(ps);
    if (!l || ps->lx->has_err) return l;
    TokKind k = ps->lx->cur.kind;
    if (k == TOK_ASSIGN || k == TOK_PLUS_EQ || k == TOK_MINUS_EQ || k == TOK_MUL_EQ || k == TOK_DIV_EQ) {
        if (l->kind != AST_VAR) {
            lex_error(ps->lx, ps->lx->cur.line, ps->lx->cur.col, L"Left side of assignment must be a variable");
            ast_free(l);
            return NULL;
        }
        int32_t ln = ps->lx->cur.line;
        lx_next(ps->lx);
        AstNode* r = parse_expr(ps);
        if (!r) { ast_free(l); return NULL; }
        AstNode* a = ast_new(AST_ASSIGN, ln);
        a->op = k;
        a->left = l;
        a->right = r;
        return a;
    }
    return l;
}

static AstNode* parse_decl(Parser* ps, int consume_semi) {
    int32_t ln = ps->lx->cur.line;
    lx_next(ps->lx); /* consume 'int' */
    AstNode* blk = ast_new(AST_BLOCK, ln);
    while (1) {
        if (ps->lx->cur.kind != TOK_IDENT) {
            lex_error(ps->lx, ps->lx->cur.line, ps->lx->cur.col, L"Expected variable name after 'int'");
            ast_free(blk);
            return NULL;
        }
        AstNode* d = ast_new(AST_DECL, ps->lx->cur.line);
        wcsncpy_s(d->name, AC_MAX_KEY_TEXT, ps->lx->cur.text, _TRUNCATE);
        lx_next(ps->lx);
        if (ps->lx->cur.kind == TOK_ASSIGN) {
            lx_next(ps->lx);
            d->left = parse_expr(ps);
            if (!d->left) { ast_free(d); ast_free(blk); return NULL; }
        }
        ast_push(blk, d);
        if (ps->lx->cur.kind == TOK_COMMA) {
            lx_next(ps->lx);
        } else {
            break;
        }
    }
    if (consume_semi) {
        if (!expect(ps, TOK_SEMI, L"Expected ';' after variable declaration")) {
            ast_free(blk);
            return NULL;
        }
    }
    return blk;
}

static AstNode* parse_block(Parser* ps) {
    int32_t ln = ps->lx->cur.line;
    lx_next(ps->lx); /* '{' */
    AstNode* blk = ast_new(AST_BLOCK, ln);
    while (!ps->lx->has_err && ps->lx->cur.kind != TOK_RBRACE && ps->lx->cur.kind != TOK_EOF) {
        AstNode* s = parse_stmt(ps);
        if (!s) { ast_free(blk); return NULL; }
        ast_push(blk, s);
    }
    if (!expect(ps, TOK_RBRACE, L"Expected '}'")) {
        ast_free(blk);
        return NULL;
    }
    return blk;
}

static AstNode* parse_stmt(Parser* ps) {
    Lexer* lx = ps->lx;
    if (lx->has_err) return NULL;
    Token t = lx->cur;

    if (t.kind == TOK_LBRACE) return parse_block(ps);
    if (t.kind == TOK_SEMI) { lx_next(lx); return ast_new(AST_BLOCK, t.line); }
    if (t.kind == TOK_KW_INT) return parse_decl(ps, 1);

    if (t.kind == TOK_KW_BREAK) {
        lx_next(lx);
        if (!expect(ps, TOK_SEMI, L"Expected ';' after 'break'")) return NULL;
        return ast_new(AST_BREAK, t.line);
    }
    if (t.kind == TOK_KW_CONTINUE) {
        lx_next(lx);
        if (!expect(ps, TOK_SEMI, L"Expected ';' after 'continue'")) return NULL;
        return ast_new(AST_CONTINUE, t.line);
    }
    if (t.kind == TOK_KW_IF) {
        lx_next(lx);
        if (!expect(ps, TOK_LPAREN, L"Expected '(' after 'if'")) return NULL;
        AstNode* cond = parse_expr(ps);
        if (!cond || !expect(ps, TOK_RPAREN, L"Expected ')' after if condition")) { ast_free(cond); return NULL; }
        AstNode* then_b = parse_stmt(ps);
        if (!then_b) { ast_free(cond); return NULL; }
        AstNode* else_b = NULL;
        if (lx->cur.kind == TOK_KW_ELSE) {
            lx_next(lx);
            else_b = parse_stmt(ps);
            if (!else_b) { ast_free(cond); ast_free(then_b); return NULL; }
        }
        AstNode* n = ast_new(AST_IF, t.line);
        n->cond = cond; n->left = then_b; n->right = else_b;
        return n;
    }
    if (t.kind == TOK_KW_WHILE) {
        lx_next(lx);
        if (!expect(ps, TOK_LPAREN, L"Expected '(' after 'while'")) return NULL;
        AstNode* cond = parse_expr(ps);
        if (!cond || !expect(ps, TOK_RPAREN, L"Expected ')' after while condition")) { ast_free(cond); return NULL; }
        AstNode* body = parse_stmt(ps);
        if (!body) { ast_free(cond); return NULL; }
        AstNode* n = ast_new(AST_WHILE, t.line);
        n->cond = cond; n->left = body;
        return n;
    }
    if (t.kind == TOK_KW_FOR) {
        lx_next(lx);
        if (!expect(ps, TOK_LPAREN, L"Expected '(' after 'for'")) return NULL;
        AstNode* init = NULL;
        if (lx->cur.kind == TOK_KW_INT) {
            init = parse_decl(ps, 0);
            if (!init) return NULL;
        } else if (lx->cur.kind != TOK_SEMI) {
            init = parse_expr(ps);
            if (!init) return NULL;
        }
        if (!expect(ps, TOK_SEMI, L"Expected ';' in for loop")) { ast_free(init); return NULL; }

        AstNode* cond = NULL;
        if (lx->cur.kind != TOK_SEMI) {
            cond = parse_expr(ps);
            if (!cond) { ast_free(init); return NULL; }
        }
        if (!expect(ps, TOK_SEMI, L"Expected ';' in for loop")) { ast_free(init); ast_free(cond); return NULL; }

        AstNode* step = NULL;
        if (lx->cur.kind != TOK_RPAREN) {
            step = parse_expr(ps);
            if (!step) { ast_free(init); ast_free(cond); return NULL; }
        }
        if (!expect(ps, TOK_RPAREN, L"Expected ')' after for clauses")) { ast_free(init); ast_free(cond); ast_free(step); return NULL; }

        AstNode* body = parse_stmt(ps);
        if (!body) { ast_free(init); ast_free(cond); ast_free(step); return NULL; }

        AstNode* n = ast_new(AST_FOR, t.line);
        n->left = init; n->cond = cond; n->step = step; n->right = body;
        return n;
    }

    AstNode* e = parse_expr(ps);
    if (!e) return NULL;
    if (!expect(ps, TOK_SEMI, L"Expected ';' after statement")) { ast_free(e); return NULL; }
    AstNode* s = ast_new(AST_EXPR_STMT, t.line);
    s->left = e;
    return s;
}

static AstNode* parse_program(const wchar_t* src, AC_ScriptValidation* out_res) {
    Lexer lx;
    memset(&lx, 0, sizeof(lx));
    lx.src = src ? src : L"";
    lx.line = 1;
    lx.col = 1;
    lx_next(&lx);

    Parser ps;
    ps.lx = &lx;
    AstNode* root = ast_new(AST_BLOCK, 1);

    while (!lx.has_err && lx.cur.kind != TOK_EOF) {
        AstNode* s = parse_stmt(&ps);
        if (!s) break;
        ast_push(root, s);
    }

    if (out_res) {
        memset(out_res, 0, sizeof(*out_res));
        if (lx.has_err) {
            out_res->valid = 0;
            out_res->error_line = lx.err_line;
            out_res->error_col = lx.err_col;
            wcsncpy_s(out_res->error_msg, AC_MAX_ERR_TEXT, lx.err_msg, _TRUNCATE);
        } else {
            out_res->valid = 1;
            if (root->list_len > 0 && root->list[0]->kind == AST_EXPR_STMT) {
                AstNode* e = root->list[0]->left;
                if (e && e->kind == AST_CALL && wcscmp(e->name, L"hotkey") == 0 &&
                    e->list_len == 1 && e->list[0]->kind == AST_STR) {
                    wcsncpy_s(out_res->declared_hotkey, AC_MAX_KEY_TEXT, e->list[0]->name, _TRUNCATE);
                }
            }
        }
    }

    if (lx.has_err) {
        ast_free(root);
        return NULL;
    }
    return root;
}

/* ---- Evaluator ---- */
#define MAX_VARS 256

typedef enum {
    FLOW_NORMAL = 0,
    FLOW_BREAK = 1,
    FLOW_CONTINUE = 2,
    FLOW_ABORT = 3
} ExecFlow;

typedef struct {
    wchar_t   name[AC_MAX_KEY_TEXT];
    ScriptVal val;
} ScriptVar;

typedef struct {
    ScriptVar vars[MAX_VARS];
    int32_t   var_count;
    int32_t   steps;
    int32_t   max_steps;
    uint32_t  rng;
    HANDLE    stop_event;
    int32_t   has_err;
    wchar_t   err_msg[AC_MAX_ERR_TEXT];
} ScriptVM;

static ScriptVar* vm_find_var(ScriptVM* vm, const wchar_t* name) {
    for (int32_t i = 0; i < vm->var_count; i++) {
        if (wcscmp(vm->vars[i].name, name) == 0) return &vm->vars[i];
    }
    return NULL;
}

static ScriptVar* vm_set_var(ScriptVM* vm, const wchar_t* name, ScriptVal val) {
    ScriptVar* v = vm_find_var(vm, name);
    if (v) { v->val = val; return v; }
    if (vm->var_count < MAX_VARS) {
        v = &vm->vars[vm->var_count++];
        wcsncpy_s(v->name, AC_MAX_KEY_TEXT, name, _TRUNCATE);
        v->val = val;
        return v;
    }
    return NULL;
}

static int vm_check_step(ScriptVM* vm) {
    if (vm->has_err) return 0;
    if (ac_interruptible_wait(vm->stop_event, 0.0)) return 0;
    vm->steps++;
    if (vm->steps > vm->max_steps) {
        vm->has_err = 1;
        wcsncpy_s(vm->err_msg, AC_MAX_ERR_TEXT, L"Script step limit exceeded", _TRUNCATE);
        return 0;
    }
    return 1;
}

static ScriptVal eval_expr(ScriptVM* vm, AstNode* n);

static void do_mouse_click(int32_t btn, AstNode* call, ScriptVM* vm) {
    int32_t use_fixed = 0;
    int32_t x = 0, y = 0;
    if (call->list_len == 1) {
        ScriptVal a = eval_expr(vm, call->list[0]);
        if (a.kind == VAL_POINT) { use_fixed = 1; x = a.x; y = a.y; }
    } else if (call->list_len >= 2) {
        ScriptVal ax = eval_expr(vm, call->list[0]);
        ScriptVal ay = eval_expr(vm, call->list[1]);
        use_fixed = 1;
        x = (int32_t)ax.i;
        y = (int32_t)ay.i;
    }
    if (vm->has_err || ac_interruptible_wait(vm->stop_event, 0.0)) return;
    POINT orig = {0, 0};
    int32_t moved = 0;
    ac_mouse_down(btn, use_fixed, x, y, 0, &orig, &moved);
    ac_interruptible_wait(vm->stop_event, 8.0);
    ac_mouse_up(btn, 0, orig, moved);
    InterlockedIncrement64(&g_total_clicks);
}

static ScriptVal eval_call(ScriptVM* vm, AstNode* n) {
    const wchar_t* fn = n->name;
    if (wcscmp(fn, L"mouse") == 0) {
        POINT pt = {0, 0};
        GetCursorPos(&pt);
        return val_pt(pt.x, pt.y);
    }
    if (wcscmp(fn, L"point") == 0) {
        int32_t x = n->list_len > 0 ? (int32_t)eval_expr(vm, n->list[0]).i : 0;
        int32_t y = n->list_len > 1 ? (int32_t)eval_expr(vm, n->list[1]).i : 0;
        return val_pt(x, y);
    }
    if (wcscmp(fn, L"rand") == 0) {
        if (n->list_len == 0) {
            return val_int(ac_rand_int(&vm->rng, 10000, 100000));
        } else if (n->list_len == 1) {
            uint32_t seed = (uint32_t)eval_expr(vm, n->list[0]).i;
            if (seed != 0) vm->rng = seed;
            return val_int(ac_rand_int(&vm->rng, 10000, 100000));
        } else {
            int32_t a = (int32_t)eval_expr(vm, n->list[0]).i;
            int32_t b = (int32_t)eval_expr(vm, n->list[1]).i;
            if (b < a) { int32_t t = a; a = b; b = t; }
            return val_int(ac_rand_int(&vm->rng, a, b));
        }
    }
    if (wcscmp(fn, L"left") == 0)   { do_mouse_click(AC_ACT_MOUSE_LEFT, n, vm); return val_int(0); }
    if (wcscmp(fn, L"right") == 0)  { do_mouse_click(AC_ACT_MOUSE_RIGHT, n, vm); return val_int(0); }
    if (wcscmp(fn, L"middle") == 0) { do_mouse_click(AC_ACT_MOUSE_MIDDLE, n, vm); return val_int(0); }
    if (wcscmp(fn, L"dblclick") == 0) {
        do_mouse_click(AC_ACT_MOUSE_LEFT, n, vm);
        ac_interruptible_wait(vm->stop_event, 35.0);
        do_mouse_click(AC_ACT_MOUSE_LEFT, n, vm);
        return val_int(0);
    }
    if (wcscmp(fn, L"move") == 0) {
        if (n->list_len == 1) {
            ScriptVal a = eval_expr(vm, n->list[0]);
            if (a.kind == VAL_POINT) ac_mouse_move_to(a.x, a.y);
        } else if (n->list_len >= 2) {
            int32_t x = (int32_t)eval_expr(vm, n->list[0]).i;
            int32_t y = (int32_t)eval_expr(vm, n->list[1]).i;
            ac_mouse_move_to(x, y);
        }
        return val_int(0);
    }
    if (wcscmp(fn, L"drag") == 0 && n->list_len >= 4) {
        int32_t x1 = (int32_t)eval_expr(vm, n->list[0]).i;
        int32_t y1 = (int32_t)eval_expr(vm, n->list[1]).i;
        int32_t x2 = (int32_t)eval_expr(vm, n->list[2]).i;
        int32_t y2 = (int32_t)eval_expr(vm, n->list[3]).i;
        int32_t ms = n->list_len >= 5 ? (int32_t)eval_expr(vm, n->list[4]).i : 180;
        if (ms < 20) ms = 20;
        POINT orig = {0, 0};
        ac_mouse_down(AC_ACT_MOUSE_LEFT, 1, x1, y1, 0, &orig, NULL);
        for (int32_t s = 1; s <= 12; s++) {
            if (ac_interruptible_wait(vm->stop_event, (double)ms / 12.0)) break;
            ac_mouse_move_to(x1 + (x2 - x1) * s / 12, y1 + (y2 - y1) * s / 12);
        }
        ac_mouse_up(AC_ACT_MOUSE_LEFT, 0, orig, 0);
        InterlockedIncrement64(&g_total_clicks);
        return val_int(0);
    }
    if (wcscmp(fn, L"wheel") == 0) {
        int32_t d = n->list_len >= 1 ? (int32_t)eval_expr(vm, n->list[0]).i : 120;
        ac_wheel_delta(d);
        InterlockedIncrement64(&g_total_clicks);
        return val_int(0);
    }
    if (wcscmp(fn, L"pixel") == 0) {
        int32_t x = 0, y = 0;
        if (n->list_len == 1) {
            ScriptVal a = eval_expr(vm, n->list[0]);
            if (a.kind == VAL_POINT) { x = a.x; y = a.y; }
        } else if (n->list_len >= 2) {
            x = (int32_t)eval_expr(vm, n->list[0]).i;
            y = (int32_t)eval_expr(vm, n->list[1]).i;
        }
        return val_int((int64_t)ac_get_pixel_rgb(x, y));
    }
    if (wcscmp(fn, L"keyboard") == 0 || wcscmp(fn, L"hotkey") == 0) {
        if (n->list_len >= 1) {
            ScriptVal s = eval_expr(vm, n->list[0]);
            if (s.kind == VAL_STR) {
                AC_KeyCombo combo;
                if (ac_parse_combo(s.str, &combo)) {
                    ac_key_combo_down(&combo);
                    ac_interruptible_wait(vm->stop_event, 8.0);
                    ac_key_combo_up(&combo);
                    InterlockedIncrement64(&g_total_clicks);
                }
            }
        }
        return val_int(0);
    }
    if (wcscmp(fn, L"pause") == 0) {
        if (n->list_len >= 1) {
            int64_t ms = eval_expr(vm, n->list[0]).i;
            if (ms > 0) ac_interruptible_wait(vm->stop_event, (double)ms);
        }
        return val_int(0);
    }
    if (wcscmp(fn, L"stopped") == 0) {
        return val_int(ac_interruptible_wait(vm->stop_event, 0.0) ? 1 : 0);
    }
    return val_int(0);
}

static ScriptVal eval_expr(ScriptVM* vm, AstNode* n) {
    if (!n || !vm_check_step(vm)) return val_int(0);

    switch (n->kind) {
        case AST_NUM: return val_int(n->num_val);
        case AST_STR: {
            ScriptVal v;
            memset(&v, 0, sizeof(v));
            v.kind = VAL_STR;
            wcsncpy_s(v.str, AC_MAX_KEY_TEXT, n->name, _TRUNCATE);
            return v;
        }
        case AST_VAR: {
            ScriptVar* v = vm_find_var(vm, n->name);
            return v ? v->val : val_int(0);
        }
        case AST_CALL: return eval_call(vm, n);
        case AST_MEMBER: {
            ScriptVal base = eval_expr(vm, n->left);
            if (base.kind == VAL_POINT) {
                if (wcscmp(n->name, L"x") == 0) return val_int(base.x);
                if (wcscmp(n->name, L"y") == 0) return val_int(base.y);
            }
            return val_int(0);
        }
        case AST_UNARY: {
            if (n->op == TOK_INC || n->op == TOK_DEC) {
                if (n->left && n->left->kind == AST_VAR) {
                    ScriptVar* v = vm_find_var(vm, n->left->name);
                    if (!v) v = vm_set_var(vm, n->left->name, val_int(0));
                    if (v) {
                        v->val.i += (n->op == TOK_INC) ? 1 : -1;
                        return v->val;
                    }
                }
                return val_int(0);
            }
            ScriptVal r = eval_expr(vm, n->left);
            if (n->op == TOK_MINUS) return val_int(-r.i);
            if (n->op == TOK_NOT)   return val_int(r.i == 0 ? 1 : 0);
            return r;
        }
        case AST_POSTFIX: {
            if (n->left && n->left->kind == AST_VAR) {
                ScriptVar* v = vm_find_var(vm, n->left->name);
                if (!v) v = vm_set_var(vm, n->left->name, val_int(0));
                if (v) {
                    ScriptVal old = v->val;
                    v->val.i += (n->op == TOK_INC) ? 1 : -1;
                    return old;
                }
            }
            return val_int(0);
        }
        case AST_ASSIGN: {
            ScriptVal r = eval_expr(vm, n->right);
            ScriptVar* v = vm_find_var(vm, n->left->name);
            if (!v) v = vm_set_var(vm, n->left->name, val_int(0));
            if (!v) return val_int(0);
            if (n->op == TOK_ASSIGN) v->val = r;
            else if (n->op == TOK_PLUS_EQ)  v->val.i += r.i;
            else if (n->op == TOK_MINUS_EQ) v->val.i -= r.i;
            else if (n->op == TOK_MUL_EQ)   v->val.i *= r.i;
            else if (n->op == TOK_DIV_EQ && r.i != 0) v->val.i /= r.i;
            return v->val;
        }
        case AST_BINOP: {
            if (n->op == TOK_AND) {
                if (eval_expr(vm, n->left).i == 0) return val_int(0);
                return val_int(eval_expr(vm, n->right).i != 0 ? 1 : 0);
            }
            if (n->op == TOK_OR) {
                if (eval_expr(vm, n->left).i != 0) return val_int(1);
                return val_int(eval_expr(vm, n->right).i != 0 ? 1 : 0);
            }
            ScriptVal l = eval_expr(vm, n->left);
            ScriptVal r = eval_expr(vm, n->right);
            switch (n->op) {
                case TOK_PLUS:  return val_int(l.i + r.i);
                case TOK_MINUS: return val_int(l.i - r.i);
                case TOK_MUL:   return val_int(l.i * r.i);
                case TOK_DIV:   return val_int(r.i != 0 ? l.i / r.i : 0);
                case TOK_MOD:   return val_int(r.i != 0 ? l.i % r.i : 0);
                case TOK_EQ:    return val_int(l.i == r.i ? 1 : 0);
                case TOK_NEQ:   return val_int(l.i != r.i ? 1 : 0);
                case TOK_LT:    return val_int(l.i <  r.i ? 1 : 0);
                case TOK_LE:    return val_int(l.i <= r.i ? 1 : 0);
                case TOK_GT:    return val_int(l.i >  r.i ? 1 : 0);
                case TOK_GE:    return val_int(l.i >= r.i ? 1 : 0);
                default:        return val_int(0);
            }
        }
        default: return val_int(0);
    }
}

static ExecFlow exec_stmt(ScriptVM* vm, AstNode* n) {
    if (!n || !vm_check_step(vm)) return FLOW_ABORT;

    switch (n->kind) {
        case AST_BLOCK: {
            for (int32_t i = 0; i < n->list_len; i++) {
                ExecFlow f = exec_stmt(vm, n->list[i]);
                if (f != FLOW_NORMAL) return f;
            }
            return FLOW_NORMAL;
        }
        case AST_DECL: {
            ScriptVal v = n->left ? eval_expr(vm, n->left) : val_int(0);
            vm_set_var(vm, n->name, v);
            return vm->has_err ? FLOW_ABORT : FLOW_NORMAL;
        }
        case AST_EXPR_STMT: {
            eval_expr(vm, n->left);
            return vm->has_err ? FLOW_ABORT : FLOW_NORMAL;
        }
        case AST_BREAK:    return FLOW_BREAK;
        case AST_CONTINUE: return FLOW_CONTINUE;
        case AST_IF: {
            if (eval_expr(vm, n->cond).i != 0) return exec_stmt(vm, n->left);
            if (n->right) return exec_stmt(vm, n->right);
            return FLOW_NORMAL;
        }
        case AST_WHILE: {
            while (vm_check_step(vm)) {
                if (eval_expr(vm, n->cond).i == 0) break;
                ExecFlow f = exec_stmt(vm, n->left);
                if (f == FLOW_BREAK) break;
                if (f == FLOW_ABORT) return FLOW_ABORT;
            }
            return vm->has_err ? FLOW_ABORT : FLOW_NORMAL;
        }
        case AST_FOR: {
            if (n->left) {
                if (n->left->kind == AST_BLOCK) {
                    ExecFlow f = exec_stmt(vm, n->left);
                    if (f == FLOW_ABORT) return FLOW_ABORT;
                } else {
                    eval_expr(vm, n->left);
                }
            }
            while (vm_check_step(vm)) {
                if (n->cond && eval_expr(vm, n->cond).i == 0) break;
                ExecFlow f = exec_stmt(vm, n->right);
                if (f == FLOW_BREAK) break;
                if (f == FLOW_ABORT) return FLOW_ABORT;
                if (n->step) eval_expr(vm, n->step);
            }
            return vm->has_err ? FLOW_ABORT : FLOW_NORMAL;
        }
        default: return FLOW_NORMAL;
    }
}

AC_API void AC_CALL ac_script_validate(const wchar_t* script_text, AC_ScriptValidation* out_res) {
    AstNode* root = parse_program(script_text, out_res);
    if (root) ast_free(root);
}

int32_t ac_script_exec_internal(const wchar_t* script_text, int32_t max_steps, HANDLE stop_event, AC_ScriptValidation* out_res) {
    AC_ScriptValidation val;
    AstNode* root = parse_program(script_text, &val);
    if (!root) {
        if (out_res) *out_res = val;
        return 0;
    }

    ScriptVM* vm = (ScriptVM*)calloc(1, sizeof(ScriptVM));
    if (!vm) {
        ast_free(root);
        return 0;
    }
    vm->max_steps = max_steps > 0 ? max_steps : 1000000;
    vm->rng = (uint32_t)GetTickCount64() ^ 0x9E3779B9u;
    vm->stop_event = stop_event;

    /* Skip line-1 hotkey("...") declaration if it's the first statement */
    int32_t start_idx = 0;
    if (val.declared_hotkey[0] != L'\0' && root->list_len > 0) {
        start_idx = 1;
    }

    for (int32_t i = start_idx; i < root->list_len; i++) {
        ExecFlow f = exec_stmt(vm, root->list[i]);
        if (f != FLOW_NORMAL) break;
    }

    if (out_res) {
        *out_res = val;
        if (vm->has_err) {
            out_res->valid = 0;
            wcsncpy_s(out_res->error_msg, AC_MAX_ERR_TEXT, vm->err_msg, _TRUNCATE);
        }
    }

    int32_t ok = vm->has_err ? 0 : 1;
    free(vm);
    ast_free(root);
    return ok;
}

AC_API int32_t AC_CALL ac_script_run_sync(const wchar_t* script_text, int32_t max_steps, AC_ScriptValidation* out_res) {
    return ac_script_exec_internal(script_text, max_steps, NULL, out_res);
}
