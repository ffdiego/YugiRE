// Headless Ghidra script: ExportJoeyKnowledge.java OUTPUT index|decompile [START COUNT TIMEOUT]
// Uses the existing, analysed Joey project. All operations are read-only.
import ghidra.app.script.GhidraScript;
import ghidra.app.decompiler.DecompInterface;
import ghidra.app.decompiler.DecompileResults;
import ghidra.program.model.address.Address;
import ghidra.program.model.listing.*;
import ghidra.program.model.symbol.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;

public class ExportJoeyKnowledge extends GhidraScript {
    private static final String TARGET_SHA =
        "db8fe7b7ea4b12f18a9bb1777b5f5b8eab254011db2a52571a0264725505b6de";
    private PrintWriter out;

    private static String quote(String input) {
        if (input == null) return "null";
        StringBuilder b = new StringBuilder("\"");
        for (int i = 0; i < input.length(); i++) {
            char c = input.charAt(i);
            switch (c) {
                case '"': b.append("\\\""); break;
                case '\\': b.append("\\\\"); break;
                case '\n': b.append("\\n"); break;
                case '\r': b.append("\\r"); break;
                case '\t': b.append("\\t"); break;
                default:
                    if (c < 32) b.append(String.format("\\u%04x", (int)c));
                    else b.append(c);
            }
        }
        return b.append('"').toString();
    }

    private void emit(String type, String... fields) {
        if (fields.length % 2 != 0) throw new IllegalArgumentException("Unpaired field");
        StringBuilder b = new StringBuilder("{\"kind\":").append(quote(type));
        for (int i = 0; i < fields.length; i += 2) {
            b.append(',').append(quote(fields[i])).append(':').append(quote(fields[i+1]));
        }
        out.println(b.append('}'));
    }

    private String address(Address at) {
        return at == null ? null : at.toString().toUpperCase(Locale.ROOT);
    }

    private void index() throws Exception {
        emit("meta", "executable_sha256", currentProgram.getExecutableSHA256(),
            "language", currentProgram.getLanguageID().toString(),
            "program_name", currentProgram.getName());
        FunctionManager manager = currentProgram.getFunctionManager();
        Listing listing = currentProgram.getListing();
        FunctionIterator functions = manager.getFunctions(true);
        int count = 0;
        while (functions.hasNext()) {
            monitor.checkCancelled();
            Function function = functions.next();
            String entry = address(function.getEntryPoint());
            emit("function", "address", entry, "name", function.getName(),
                "size", Long.toString(function.getBody().getNumAddresses()),
                "signature", function.getSignature().getPrototypeString(),
                "thunk", Boolean.toString(function.isThunk()));
            InstructionIterator instructions = listing.getInstructions(function.getBody(), true);
            while (instructions.hasNext()) {
                Instruction instruction = instructions.next();
                for (Reference ref : instruction.getReferencesFrom()) {
                    Address to = ref.getToAddress();
                    Function called = manager.getFunctionContaining(to);
                    emit("reference", "source_function", entry,
                        "from_address", address(ref.getFromAddress()),
                        "to_address", address(to),
                        "reference_type", ref.getReferenceType().toString(),
                        "target_function", called == null ? null : address(called.getEntryPoint()));
                }
            }
            count++;
            if (count % 250 == 0) println("Indexed " + count + " functions");
        }
        // Only strings already identified by Ghidra; not an exhaustive raw-byte scan.
        DataIterator data = listing.getDefinedData(true);
        while (data.hasNext()) {
            monitor.checkCancelled();
            Data item = data.next();
            if (item.hasStringValue()) {
                Object value = item.getValue();
                if (value != null) emit("string", "address", address(item.getAddress()),
                    "value", value.toString());
            }
            if (item.isPointer() && item.getValue() instanceof Address) {
                Address to = (Address)item.getValue();
                Function called = manager.getFunctionAt(to);
                if (called != null) emit("function_pointer", "address", address(item.getAddress()),
                    "target_function", address(to));
            }
        }
        SymbolIterator symbols = currentProgram.getSymbolTable().getAllSymbols(true);
        while (symbols.hasNext()) {
            monitor.checkCancelled();
            Symbol symbol = symbols.next();
            if (symbol.getName() != null && !symbol.getName().isEmpty()) {
                emit("symbol", "address", address(symbol.getAddress()),
                    "name", symbol.getName(true));
            }
        }
        emit("complete", "functions", Integer.toString(count));
        println("Indexed " + count + " functions; index export complete.");
    }

    private void decompile(int start, int count, int timeoutSeconds) throws Exception {
        DecompInterface decompiler = new DecompInterface();
        if (!decompiler.openProgram(currentProgram))
            throw new IllegalStateException("Decompiler could not open program");
        try {
            FunctionIterator functions = currentProgram.getFunctionManager().getFunctions(true);
            int position = 0, exported = 0;
            while (functions.hasNext() && exported < count) {
                monitor.checkCancelled();
                Function function = functions.next();
                if (position++ < start) continue;
                String status = "ok", code = null, error = null;
                try {
                    DecompileResults result = decompiler.decompileFunction(function, timeoutSeconds, monitor);
                    if (result.decompileCompleted() && result.getDecompiledFunction() != null) {
                        code = result.getDecompiledFunction().getC();
                    } else {
                        status = "error";
                        error = result.getErrorMessage();
                    }
                } catch (Exception ex) {
                    status = "error";
                    error = ex.toString();
                }
                emit("decompilation", "address", address(function.getEntryPoint()),
                    "status", status, "code", code, "error", error);
                exported++;
                if (exported % 50 == 0) {
                    out.flush();
                    decompiler.flushCache();
                    println("Decompiled " + exported + " / " + count + " functions");
                }
            }
            emit("complete", "functions", Integer.toString(exported));
            println("Decompilation chunk complete: " + exported + " functions from index " + start);
        } finally {
            decompiler.dispose();
        }
    }

    public void run() throws Exception {
        String[] args = getScriptArgs();
        if (args.length < 2) throw new IllegalArgumentException(
            "Usage: ExportJoeyKnowledge.java OUTPUT index|decompile [START COUNT TIMEOUT]");
        String actual = currentProgram.getExecutableSHA256();
        if (!TARGET_SHA.equalsIgnoreCase(actual))
            throw new IllegalStateException("Unexpected executable SHA256: " + actual);
        try (PrintWriter writer = new PrintWriter(new BufferedWriter(new OutputStreamWriter(
                new FileOutputStream(args[0]), StandardCharsets.UTF_8)))) {
            out = writer;
            if (args[1].equals("index")) {
                index();
            } else if (args[1].equals("decompile") && args.length == 5) {
                int start = Integer.parseInt(args[2]);
                int count = Integer.parseInt(args[3]);
                int timeoutSeconds = Integer.parseInt(args[4]);
                if (start < 0 || count < 1 || count > 500 || timeoutSeconds < 1 || timeoutSeconds > 300)
                    throw new IllegalArgumentException("Invalid batch parameters");
                decompile(start, count, timeoutSeconds);
            } else throw new IllegalArgumentException("Unknown mode or parameters");
            out.flush();
            if (out.checkError()) throw new IOException("Failed writing export");
        }
    }
}
