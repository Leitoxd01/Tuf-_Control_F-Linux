// SPDX-License-Identifier: GPL-3.0-only
#include <QResource>
extern "C" const unsigned char _binary_payload_rcc_start[];
#include <QApplication>
#include <QLabel>
#include <QPushButton>
#include <QVBoxLayout>
#include <QProgressBar>
#include <QProcess>
#include <QTemporaryDir>
#include <QTimer>
#include <QPlainTextEdit>
#include <QCloseEvent>
#include <QIcon>
#include <QFile>
#include <QCryptographicHash>

class Installer : public QWidget {
    QTemporaryDir temp;
    QProcess worker;
    QLabel *title, *message;
    QPushButton *action, *cancel;
    QProgressBar *bar;
    QPlainTextEdit *log;
    bool busy=false, ready=false;
    const QString rpm="tuf-control-0.7.0-4.x86_64.rpm";
    void closeEvent(QCloseEvent *e) override { if(busy)e->ignore();else e->accept(); }
    void finish(bool ok, QString detail={}) {
        busy=false;
        ready=ok;
        bar->hide();
        cancel->setEnabled(true);
        action->setEnabled(true);
        title->setText(ok?"TUF Control está instalado":"Instalación pendiente");
        action->setText(ok?"Abrir TUF Control":"Reintentar");
        message->setText(ok?"Puedes abrir la aplicación desde el menú de KDE.":"Revisa el mensaje antes de volver a intentarlo.");
        log->setVisible(!ok);
        log->setPlainText(detail);
        QTimer::singleShot(0,this,[this]{adjustSize();});
    }
    void run(){
        if(busy)return;
        if(ready){
            if(QProcess::startDetached("/usr/bin/tuf-control",QStringList{})) close();
            else finish(false,"No se pudo iniciar TUF Control.");
            return;
        }
        if(!temp.isValid()){finish(false,"No se pudo preparar la carpeta temporal.");return;}
        for(const auto& file:QStringList{"migrar.sh","SHA256SUMS",rpm}){
            QString out=temp.filePath(file);
            if(QFile::exists(out))QFile::remove(out);
            if(!QFile::copy(":/"+file,out)){finish(false,"No se pudo extraer "+file);return;}
        }
        busy=true;
        title->setText("Instalando TUF Control");
        message->setText("Confirma la autorización de KDE cuando aparezca.");
        log->hide();bar->show();action->setEnabled(false);cancel->setEnabled(false);
        worker.setWorkingDirectory(temp.path());
        worker.start("/bin/bash",{temp.filePath("migrar.sh")});
    }
public:
    Installer(){
        setWindowTitle("Instalador de TUF Control");
        QPixmap logo(":/tuf-control.png");
        setWindowIcon(QIcon(logo));
        setFixedWidth(466);
        setStyleSheet(R"(
        QWidget { background:#17181c; color:#f4f4f6; font:14px 'Noto Sans'; }
        QLabel#brand {font:bold 29px 'Noto Sans';}
        QLabel#sub {font:13px 'Noto Sans';color:#b2b5bf;}
        QLabel#title {font:bold 16px 'Noto Sans';}
        QLabel#rule {background:#35363d;}
        QPushButton {background:#292b32; border-radius:7px; padding:11px 16px;font:bold 14px 'Noto Sans';}
        QPushButton:hover {background:#3d404b;}
        QPushButton#go {background:#ffc342;color:#201703;}
        QPushButton#go:hover {background:#ffd574;}
        QPushButton:disabled,QPushButton#go:disabled {color:#989ba4;background:#2a2c33;}
        QPlainTextEdit {background:#202126;border:1px solid #45474e;font:12px monospace;}
        QProgressBar {background:#34363c;border:none;} QProgressBar::chunk {background:#ffc342;}
        )");
        auto root=new QVBoxLayout(this);
        root->setContentsMargins(32,30,32,26);root->setSpacing(7);
        auto label=[&](QString text,QString id){
            auto l=new QLabel(text);l->setObjectName(id);l->setAlignment(Qt::AlignCenter);
            l->setWordWrap(true);root->addWidget(l);return l;
        };
        label("","")->setPixmap(logo.scaled(112,112,Qt::KeepAspectRatio,Qt::SmoothTransformation));
        root->addSpacing(4);
        label("TUF Control","brand");
        label("Versión 0.7.0-4   ·   Nobara Linux   ·   x86_64","sub");
        root->addSpacing(14);label("","rule")->setFixedHeight(1);root->addSpacing(12);
        title=label("Instalar TUF Control","title");
        message=label("Cierra la aplicación antes de continuar. KDE te pedirá autorización para instalar el paquete local.","sub");
        message->setFixedWidth(402);
        bar=new QProgressBar;bar->setRange(0,0);bar->setFixedHeight(4);bar->hide();root->addWidget(bar);
        log=new QPlainTextEdit;log->setReadOnly(true);log->setFixedHeight(100);log->hide();root->addWidget(log);
        root->addSpacing(15);
        auto row=new QHBoxLayout;row->setSpacing(10);root->addLayout(row);
        cancel=new QPushButton("Cerrar");action=new QPushButton("Instalar");
        action->setObjectName("go");row->addWidget(cancel,1);row->addWidget(action,2);
        connect(cancel,&QPushButton::clicked,this,&QWidget::close);
        connect(action,&QPushButton::clicked,this,&Installer::run);
        worker.setProcessChannelMode(QProcess::MergedChannels);
        connect(&worker,&QProcess::finished,this,[this](int code,QProcess::ExitStatus status){
            finish(code==0&&status==QProcess::NormalExit,QString::fromUtf8(worker.readAll()).right(1800));
        });
        connect(&worker,&QProcess::errorOccurred,this,[this](QProcess::ProcessError e){
            if(e==QProcess::FailedToStart)finish(false,worker.errorString());
        });
        QProcess query;
        query.start("/usr/bin/rpm",{"-q","--qf","%{VERSION}-%{RELEASE}","tuf-control"});
        if(query.waitForFinished(4000)&&query.exitCode()==0){
            if(query.readAllStandardOutput()=="0.7.0-4"&&QFile::exists("/usr/bin/tuf-control"))finish(true);
            else {title->setText("Actualizar TUF Control");action->setText("Actualizar");}
        }
    }
};
int main(int argc,char **argv){
    QApplication app(argc,argv);
    if(!QResource::registerResource(_binary_payload_rcc_start))return 1;
    QApplication::setStyle("Fusion");
    if (app.arguments().contains("--verificar")) {
        QTemporaryDir test; if(!test.isValid())return 2;
        QString dest=test.filePath("app.rpm");
        if(!QFile::copy(":/tuf-control-0.7.0-4.x86_64.rpm",dest))return 3;
        QFile file(dest), sums(":/SHA256SUMS");
        if(!file.open(QFile::ReadOnly)||!sums.open(QFile::ReadOnly))return 4;
        return sums.readAll().startsWith(QCryptographicHash::hash(file.readAll(),QCryptographicHash::Sha256).toHex()+"  ")?0:5;
    }
    Installer window;
    window.show();
    if(app.arguments().contains("--preview"))QTimer::singleShot(400,&window,[&]{
        app.exit(window.grab().save("Instalador.png")?0:1);
    });
    return app.exec();
}
