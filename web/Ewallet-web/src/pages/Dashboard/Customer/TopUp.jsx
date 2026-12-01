import { useState } from "react";
import { Sidebar } from "@/components/Sidebar"; // Sesuaikan path import Sidebar-mu

const PAYMENT_METHODS = [
  {
    id: "bank_transfer",
    title: "Transfer bank",
    subtitle: "Pembayaran simulasi",
  },
  {
    id: "qris",
    title: "QRIS",
    subtitle: "Pembayaran simulasi",
  },
];

export default function TopUpPage() {
  const [activeMenu, setActiveMenu] = useState("topup");
  const [amount, setAmount] = useState("250000");
  const [selectedMethod, setSelectedMethod] = useState("bank_transfer");
  const [logoutError, setLogoutError] = useState("");

  const formatRupiah = (value) => {
    const numberString = value.replace(/[^,\d]/g, "");
    if (!numberString) return "";
    return "Rp " + Number(numberString).toLocaleString("id-ID");
  };

  const handleAmountChange = (e) => {
    const rawValue = e.target.value.replace(/\D/g, "");
    setAmount(rawValue);
  };

  const handleSubmit = (e) => {
    e.preventDefault();
    if (!amount || Number(amount) <= 0) return;

    console.log({
      nominal: Number(amount),
      metode: selectedMethod,
    });
  };

  return (
    <div className="min-h-screen flex bg-[#f8faf9] text-[#17231f]">
      <Sidebar
        activeMenu={activeMenu}
        onSelectMenu={setActiveMenu}
        onLogoutError={setLogoutError}
      />

      <main className="flex-1 p-8 lg:px-12 lg:py-9 overflow-y-auto">
        {logoutError && (
          <div className="mb-4 rounded-lg bg-red-50 border border-red-200 px-4 py-3 text-xs text-red-700">
            {logoutError}
          </div>
        )}

        <header className="flex flex-col sm:flex-row sm:items-start justify-between gap-4 mb-8">
          <div>
            <p className="text-[11px] font-semibold tracking-wider text-[#2f6f5e] uppercase">
              Transaksi
            </p>
            <h1 className="text-2xl sm:text-[28px] font-bold tracking-tight text-[#17231f] mt-1">
              Isi saldo
            </h1>
            <p className="text-xs sm:text-sm text-[#6d7c77] mt-1.5">
              Pilih nominal dan metode pembayaran yang tersedia.
            </p>
          </div>

          <div className="self-start flex items-center gap-2.5 bg-white border border-[#e6ece9] rounded-full py-1.5 pl-2 pr-4 shadow-[0_1px_2px_rgba(0,0,0,0.02)]">
            <div className="w-7 h-7 rounded-full bg-[#2b5b4e] text-white text-[11px] font-semibold flex items-center justify-center">
              NP
            </div>
            <span className="text-xs font-medium text-[#17231f]">Nadia</span>
          </div>
        </header>

        <div className="grid grid-cols-1 lg:grid-cols-12 gap-6 items-start">
          <section className="lg:col-span-8 bg-white rounded-2xl border border-[#edf2ef] p-6 sm:p-8 shadow-[0_1px_3px_rgba(0,0,0,0.02)]">
            <h2 className="text-base sm:text-lg font-semibold text-[#17231f]">
              Buat permintaan isi saldo
            </h2>
            <p className="text-xs text-[#7c8c86] mt-1">
              Saldo baru bertambah setelah pembayaran dikonfirmasi.
            </p>

            <form onSubmit={handleSubmit} className="mt-7">
              <div>
                <label
                  htmlFor="nominal"
                  className="block text-xs font-medium text-[#5b6964] mb-2"
                >
                  Nominal isi saldo
                </label>
                <input
                  id="nominal"
                  type="text"
                  inputMode="numeric"
                  value={formatRupiah(amount)}
                  onChange={handleAmountChange}
                  placeholder="Rp 0"
                  className="w-full sm:max-w-xs px-3.5 py-2.5 rounded-xl border border-transparent focus:border-[#2b5b4e] focus:bg-[#f8faf9] text-sm font-medium text-[#17231f] outline-none transition-colors"
                />
              </div>

              <div className="mt-6">
                <p className="text-xs font-medium text-[#5b6964] mb-3">
                  Metode pembayaran
                </p>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-3.5">
                  {PAYMENT_METHODS.map((method) => {
                    const isSelected = selectedMethod === method.id;
                    return (
                      <button
                        key={method.id}
                        type="button"
                        onClick={() => setSelectedMethod(method.id)}
                        className={`text-left p-5 rounded-xl transition-all cursor-pointer border ${
                          isSelected
                            ? "bg-[#edf2ef] border-[#dce6e1]"
                            : "bg-white border-transparent hover:bg-[#f7faf8]"
                        }`}
                      >
                        <p className="text-sm font-semibold text-[#17231f]">
                          {method.title}
                        </p>
                        <p className="text-xs text-[#7c8c86] mt-1">
                          {method.subtitle}
                        </p>
                      </button>
                    );
                  })}
                </div>
              </div>

              <div className="mt-14">
                <button
                  type="submit"
                  className="w-full py-3.5 px-5 rounded-xl bg-[#2b5b4e] hover:bg-[#234e42] active:scale-[0.99] text-white text-xs sm:text-sm font-medium text-left transition-all cursor-pointer"
                >
                  Lanjutkan pembayaran
                </button>
              </div>
            </form>
          </section>

          <aside className="lg:col-span-4 bg-white rounded-2xl border border-[#edf2ef] p-6 sm:p-7 shadow-[0_1px_3px_rgba(0,0,0,0.02)]">
            <h2 className="text-base sm:text-lg font-semibold text-[#17231f]">
              Ringkasan akun
            </h2>

            <div className="mt-5">
              <p className="text-xs text-[#7c8c86]">Saldo saat ini</p>
              <p className="text-2xl sm:text-[26px] font-bold tracking-tight text-[#17231f] mt-1">
                Rp 1.250.000
              </p>
            </div>

            <hr className="my-5 border-[#edf2ef]" />

            <div className="flex items-center justify-between">
              <span className="text-xs text-[#7c8c86]">Status dompet</span>
              <span className="inline-flex items-center px-3.5 py-1 rounded-full bg-[#e6f0ec] text-[#2b5b4e] text-[10px] font-bold tracking-wider uppercase">
                AKTIF
              </span>
            </div>
          </aside>
        </div>
      </main>
    </div>
  );
}