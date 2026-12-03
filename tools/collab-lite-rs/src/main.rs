mod backend;
mod dpapi;
mod model;

use backend::Backend;
use model::{Cmd, Kind, Model, Phase};
use std::time::Duration;

const FORM_BG: egui::Color32 = egui::Color32::from_rgb(245, 246, 247);
const CARD_BG: egui::Color32 = egui::Color32::WHITE;
const BORDER: egui::Color32 = egui::Color32::from_rgb(229, 231, 235);
const FIELD_BORDER: egui::Color32 = egui::Color32::from_rgb(209, 213, 219);
const TEXT: egui::Color32 = egui::Color32::from_rgb(31, 35, 41);
const MUTED: egui::Color32 = egui::Color32::from_rgb(107, 114, 128);
const ACCENT: egui::Color32 = egui::Color32::from_rgb(15, 157, 107);
const SECONDARY: egui::Color32 = egui::Color32::from_rgb(238, 240, 242);
const SUCCESS: egui::Color32 = egui::Color32::from_rgb(34, 139, 34);
const ERROR: egui::Color32 = egui::Color32::from_rgb(178, 34, 34);
const LINK: egui::Color32 = egui::Color32::from_rgb(37, 99, 235);
const LOG_BG: egui::Color32 = egui::Color32::from_rgb(250, 251, 252);

const ICON_CODE: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_input_code.svg");
const ICON_WLAN: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_wlan.svg");
const ICON_EMAIL: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_email.svg");
const ICON_LOCK: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_lock.svg");
const ICON_REFRESH: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_refresh.svg");
const ICON_SHARE: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_public_share.svg");
const ICON_LOG: egui::ImageSource<'static> =
    egui::include_image!("../assets/icons/ic_normal_white_grid_log.svg");

struct Inputs {
    code: String,
    name: String,
}

struct App {
    backend: Backend,
    inputs: Inputs,
    clipboard: Option<arboard::Clipboard>,
}

impl App {
    fn new(cc: &eframe::CreationContext<'_>) -> Self {
        install_fonts(&cc.egui_ctx);
        egui_extras::install_image_loaders(&cc.egui_ctx);
        cc.egui_ctx.set_style(app_style());

        let base_dir = std::env::current_exe()
            .ok()
            .and_then(|path| path.parent().map(|parent| parent.to_path_buf()))
            .unwrap_or_default();

        Self {
            backend: Backend::start(base_dir),
            inputs: Inputs {
                code: String::new(),
                name: String::new(),
            },
            clipboard: arboard::Clipboard::new().ok(),
        }
    }
}

impl Drop for App {
    fn drop(&mut self) {
        self.backend.stop();
    }
}

impl eframe::App for App {
    fn update(&mut self, ctx: &egui::Context, _frame: &mut eframe::Frame) {
        ctx.request_repaint_after(Duration::from_millis(200));

        let snapshot = match self.backend.shared().lock() {
            Ok(model) => model.clone(),
            Err(_) => Model::default(),
        };

        egui::CentralPanel::default()
            .frame(
                egui::Frame::none()
                    .fill(FORM_BG)
                    .inner_margin(egui::Margin::same(14.0)),
            )
            .show(ctx, |ui| {
                egui::ScrollArea::vertical()
                    .auto_shrink([false, false])
                    .show(ui, |ui| {
                        join_card(
                            ui,
                            &mut self.inputs,
                            &mut self.clipboard,
                            &self.backend,
                            snapshot.phase,
                        );
                        ui.add_space(8.0);
                        status_card(ui, &snapshot);
                        ui.add_space(8.0);
                        account_card(ui, &snapshot, &self.backend, &mut self.clipboard);
                        ui.add_space(8.0);
                        log_card(ui, &snapshot);
                        ui.add_space(4.0);
                    });
            });
    }
}

fn main() -> eframe::Result<()> {
    let options = eframe::NativeOptions {
        viewport: egui::ViewportBuilder::default()
            .with_inner_size([660.0, 680.0])
            .with_min_inner_size([660.0, 680.0])
            .with_resizable(false),
        ..Default::default()
    };

    eframe::run_native(
        concat!("Ayaka 协作轻量端 v", env!("CARGO_PKG_VERSION")),
        options,
        Box::new(|cc| Ok(Box::new(App::new(cc)))),
    )
}

// ==================== 主题 / 通用 ====================

fn app_style() -> egui::Style {
    let mut style = egui::Style::default();
    style.spacing.item_spacing = egui::vec2(8.0, 8.0);
    style.visuals = egui::Visuals::light();
    style.visuals.panel_fill = FORM_BG;
    style.visuals.window_fill = CARD_BG;
    style.visuals.override_text_color = Some(TEXT);
    style
}

fn install_fonts(ctx: &egui::Context) {
    let mut fonts = egui::FontDefinitions::default();

    for path in [
        "C:\\Windows\\Fonts\\msyh.ttc",
        "C:\\Windows\\Fonts\\msyhbd.ttc",
        "C:\\Windows\\Fonts\\simhei.ttf",
    ] {
        if let Ok(bytes) = std::fs::read(path) {
            fonts
                .font_data
                .insert("cjk".to_owned(), egui::FontData::from_owned(bytes).into());
            if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Proportional) {
                list.insert(0, "cjk".to_owned());
            }
            if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Monospace) {
                list.push("cjk".to_owned());
            }
            break;
        }
    }

    if let Ok(bytes) = std::fs::read("C:\\Windows\\Fonts\\consola.ttf") {
        fonts
            .font_data
            .insert("consolas".to_owned(), egui::FontData::from_owned(bytes).into());
        if let Some(list) = fonts.families.get_mut(&egui::FontFamily::Monospace) {
            list.insert(0, "consolas".to_owned());
        }
    }

    ctx.set_fonts(fonts);
}

fn kind_color(kind: Kind) -> egui::Color32 {
    match kind {
        Kind::Normal => TEXT,
        Kind::Success => SUCCESS,
        Kind::Error => ERROR,
    }
}

fn card<R>(ui: &mut egui::Ui, add: impl FnOnce(&mut egui::Ui) -> R) -> R {
    let width = ui.available_width();
    egui::Frame::none()
        .fill(CARD_BG)
        .stroke(egui::Stroke::new(1.0_f32, BORDER))
        .rounding(egui::Rounding::same(10.0))
        .inner_margin(egui::Margin::same(16.0))
        .show(ui, |ui| {
            ui.set_min_width((width - 32.0).max(0.0));
            add(ui)
        })
        .inner
}

fn header(ui: &mut egui::Ui, icon: egui::ImageSource<'static>, title: &str) {
    ui.horizontal(|ui| {
        ui.add(egui::Image::new(icon).fit_to_exact_size(egui::vec2(18.0, 18.0)));
        ui.add_space(6.0);
        ui.label(egui::RichText::new(title).size(16.0).strong().color(TEXT));
    });
}

fn field_label(ui: &mut egui::Ui, text: &str) {
    ui.label(egui::RichText::new(text).size(12.0).color(MUTED));
}

fn input_frame(ui: &mut egui::Ui, width: f32, widget: impl egui::Widget) -> egui::Response {
    egui::Frame::none()
        .fill(egui::Color32::WHITE)
        .stroke(egui::Stroke::new(1.0_f32, FIELD_BORDER))
        .rounding(egui::Rounding::same(6.0))
        .inner_margin(egui::Margin::symmetric(8.0, 5.0))
        .show(ui, |ui| {
            ui.set_width(width);
            ui.add(widget)
        })
        .inner
}

fn button(text: &str, primary: bool, width: f32) -> egui::Button<'static> {
    let text_color = if primary {
        egui::Color32::WHITE
    } else {
        TEXT
    };
    let fill = if primary { ACCENT } else { SECONDARY };
    egui::Button::new(egui::RichText::new(text).size(14.0).color(text_color))
        .fill(fill)
        .rounding(egui::Rounding::same(6.0))
        .min_size(egui::vec2(width, 32.0))
}

fn copy_to_clipboard(clipboard: &mut Option<arboard::Clipboard>, text: &str) {
    if text.is_empty() {
        return;
    }
    if let Some(clipboard) = clipboard.as_mut() {
        let _ = clipboard.set_text(text.to_string());
    }
}

fn open_browser(port: u16) {
    let url = format!("http://localhost:{}", port);
    let _ = std::process::Command::new("cmd")
        .args(["/C", "start", "", &url])
        .spawn();
}

// ==================== 卡片 ====================

fn join_card(
    ui: &mut egui::Ui,
    inputs: &mut Inputs,
    clipboard: &mut Option<arboard::Clipboard>,
    backend: &Backend,
    phase: Phase,
) {
    card(ui, |ui| {
        header(ui, ICON_CODE, "加入协作");
        ui.add_space(10.0);

        ui.horizontal(|ui| {
            ui.vertical(|ui| {
                field_label(ui, "邀请码");
                ui.horizontal(|ui| {
                    input_frame(
                        ui,
                        210.0,
                        egui::TextEdit::singleline(&mut inputs.code)
                            .frame(false)
                            .font(egui::TextStyle::Monospace)
                            .hint_text("A/XXXX-XXXX-XXXX-XXXX")
                            .desired_width(210.0),
                    );
                    if ui.add(button("粘贴", false, 56.0)).clicked() {
                        if let Some(clipboard) = clipboard.as_mut() {
                            if let Ok(text) = clipboard.get_text() {
                                inputs.code = text.trim().to_string();
                            }
                        }
                    }
                });
            });

            ui.add_space(18.0);

            ui.vertical(|ui| {
                field_label(ui, "显示名（自动创建协作账号，可留空）");
                ui.horizontal(|ui| {
                    input_frame(
                        ui,
                        140.0,
                        egui::TextEdit::singleline(&mut inputs.name)
                            .frame(false)
                            .desired_width(140.0),
                    );
                    let (label, command) = match phase {
                        Phase::Idle | Phase::Error => (
                            "加入协作",
                            Some(Cmd::Join {
                                code: inputs.code.clone(),
                                name: inputs.name.clone(),
                            }),
                        ),
                        Phase::Ready => ("断开", Some(Cmd::Disconnect)),
                        _ => ("取消", Some(Cmd::Disconnect)),
                    };
                    if ui.add(button(label, true, 100.0)).clicked() {
                        if let Some(command) = command {
                            backend.send(command);
                        }
                    }
                });
            });
        });

        ui.add_space(10.0);
        ui.label(
            egui::RichText::new(
                "仅凭邀请码即可加入，等同密钥请勿公开；显示名用于自动创建协作账号（留空默认 guest）。",
            )
            .size(12.0)
            .color(MUTED),
        );
    });
}

fn status_card(ui: &mut egui::Ui, model: &Model) {
    card(ui, |ui| {
        header(ui, ICON_WLAN, "状态");
        ui.add_space(8.0);

        ui.label(
            egui::RichText::new(&model.status)
                .size(13.5)
                .color(kind_color(model.status_kind)),
        );

        if !model.network.is_empty() {
            ui.add_space(4.0);
            ui.label(egui::RichText::new(&model.network).size(12.0).color(MUTED));
        }

        if !model.address.is_empty() {
            ui.add_space(4.0);
            ui.horizontal(|ui| {
                ui.add(egui::Image::new(ICON_SHARE).fit_to_exact_size(egui::vec2(14.0, 14.0)));
                ui.add_space(4.0);
                ui.label(
                    egui::RichText::new(&model.address)
                        .monospace()
                        .size(14.0)
                        .strong()
                        .color(LINK),
                );
            });
        }

        if !model.languages.is_empty() {
            ui.add_space(4.0);
            ui.label(
                egui::RichText::new(&model.languages)
                    .size(12.0)
                    .color(MUTED),
            );
        }

        ui.add_space(10.0);
        let enabled = model.open_port.is_some();
        if ui
            .add_enabled(enabled, button("打开协作页面", true, 132.0))
            .clicked()
        {
            if let Some(port) = model.open_port {
                open_browser(port);
            }
        }
    });
}

fn account_card(
    ui: &mut egui::Ui,
    model: &Model,
    backend: &Backend,
    clipboard: &mut Option<arboard::Clipboard>,
) {
    card(ui, |ui| {
        header(ui, ICON_EMAIL, "协作账号");
        ui.add_space(8.0);

        if model.pair_info.is_empty() {
            ui.label(
                egui::RichText::new("加入协作后自动创建协作账号。")
                    .size(12.0)
                    .color(MUTED),
            );
        } else {
            ui.label(
                egui::RichText::new(&model.pair_info)
                    .size(12.5)
                    .color(kind_color(model.pair_kind)),
            );
        }

        ui.add_space(10.0);
        ui.horizontal(|ui| {
            ui.add(egui::Image::new(ICON_EMAIL).fit_to_exact_size(egui::vec2(14.0, 14.0)));
            ui.add_space(4.0);
            ui.label(egui::RichText::new("邮箱").size(12.0).color(MUTED));
            ui.add_space(6.0);
            ui.label(
                egui::RichText::new(&model.email)
                    .monospace()
                    .size(13.0),
            );
            if ui
                .add_enabled(!model.email.is_empty(), button("复制", false, 58.0))
                .clicked()
            {
                copy_to_clipboard(clipboard, &model.email);
            }
        });

        ui.add_space(6.0);
        ui.horizontal(|ui| {
            ui.add(egui::Image::new(ICON_LOCK).fit_to_exact_size(egui::vec2(14.0, 14.0)));
            ui.add_space(4.0);
            ui.label(egui::RichText::new("密码").size(12.0).color(MUTED));
            ui.add_space(6.0);
            ui.label(
                egui::RichText::new(&model.password)
                    .monospace()
                    .size(13.0),
            );
            if ui
                .add_enabled(!model.password.is_empty(), button("复制", false, 58.0))
                .clicked()
            {
                copy_to_clipboard(clipboard, &model.password);
            }
        });

        if model.retry_visible {
            ui.add_space(8.0);
            ui.horizontal(|ui| {
                ui.add(egui::Image::new(ICON_REFRESH).fit_to_exact_size(egui::vec2(14.0, 14.0)));
                if ui.add(button("重试配对", false, 96.0)).clicked() {
                    backend.send(Cmd::RetryPair);
                }
            });
        }
    });
}

fn log_card(ui: &mut egui::Ui, model: &Model) {
    card(ui, |ui| {
        ui.horizontal(|ui| {
            ui.add(egui::Image::new(ICON_LOG).fit_to_exact_size(egui::vec2(18.0, 18.0)));
            ui.add_space(6.0);
            ui.label(egui::RichText::new("日志").size(16.0).strong().color(TEXT));
        });
        ui.add_space(8.0);

        egui::Frame::none()
            .fill(LOG_BG)
            .stroke(egui::Stroke::new(1.0_f32, FIELD_BORDER))
            .rounding(egui::Rounding::same(6.0))
            .inner_margin(egui::Margin::same(8.0))
            .show(ui, |ui| {
                egui::ScrollArea::vertical()
                    .max_height(100.0)
                    .auto_shrink([false, false])
                    .stick_to_bottom(true)
                    .show(ui, |ui| {
                        ui.set_width(ui.available_width());
                        for line in &model.logs {
                            ui.label(
                                egui::RichText::new(line)
                                    .monospace()
                                    .size(11.5)
                                    .color(TEXT),
                            );
                        }
                    });
            });
    });
}
